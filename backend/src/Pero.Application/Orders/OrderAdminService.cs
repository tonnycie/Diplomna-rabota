using Microsoft.EntityFrameworkCore;
using Pero.Application.Catalog;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Email;
using Pero.Domain.Audit;
using Pero.Domain.Orders;
using Pero.Domain.Settings;
using Pero.Domain.Stock;

namespace Pero.Application.Orders;

/// <summary>
/// Обработката на поръчката (Етап 13).
///
/// Три неща държи заедно и затова е една услуга:
///
/// - **състоянието** — машината от Етап 12 (Р128) плюс какво ИЗИСКВА и какво
///   ПРАВИ всеки преход (`OrderWorkflow`);
/// - **склада** — отказът и връщането вдигат бройките обратно, в същата
///   транзакция и с ред в книгата;
/// - **дневника** — всяка смяна оставя ред с автор и час.
///
/// Разделени, трите се разминават: поръчка, отказана без върната наличност, е
/// точно грешката, заради която складът получи книга.
/// </summary>
public class OrderAdminService : IOrderAdminService
{
    private readonly IPeroDbContext _context;
    private readonly ICurrentUser _tekusht;
    private readonly IEmailQueue _pisma;
    private readonly IAppUrls _urls;
    private readonly IAuditLog _dnevnik;
    private readonly IDateTime _clock;

    public OrderAdminService(
        IPeroDbContext context,
        ICurrentUser tekusht,
        IEmailQueue pisma,
        IAppUrls urls,
        IAuditLog dnevnik,
        IDateTime clock)
    {
        _context = context;
        _tekusht = tekusht;
        _pisma = pisma;
        _urls = urls;
        _dnevnik = dnevnik;
        _clock = clock;
    }

    // --- Списък ---------------------------------------------------------------

    public async Task<OrderAdminPage> ListAsync(
        OrderAdminFilters filtri,
        CancellationToken cancellationToken = default)
    {
        var zayavka = _context.Orders.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filtri.Tarsene))
        {
            var tarsene = filtri.Tarsene.Trim();

            // Четирите полета наведнъж: човекът на телефона има едно нещо в
            // ръцете си — номер, имейл, име или телефон — и не знае в кое поле
            // да го търси.
            zayavka = zayavka.Where(red =>
                EF.Functions.Like(red.Number, $"%{tarsene}%")
                || EF.Functions.Like(red.Email, $"%{tarsene}%")
                || EF.Functions.Like(red.CustomerName, $"%{tarsene}%")
                || EF.Functions.Like(red.Phone, $"%{tarsene}%"));
        }

        if (!string.IsNullOrWhiteSpace(filtri.Status))
        {
            zayavka = zayavka.Where(red => red.Status == filtri.Status);
        }

        if (!string.IsNullOrWhiteSpace(filtri.PaymentState))
        {
            zayavka = zayavka.Where(red => red.PaymentState == filtri.PaymentState);
        }

        if (!string.IsNullOrWhiteSpace(filtri.ShippingCode))
        {
            zayavka = zayavka.Where(red => red.ShippingCode == filtri.ShippingCode);
        }

        if (filtri.Ot is { } ot)
        {
            var nachalo = new DateTimeOffset(ot.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

            zayavka = zayavka.Where(red => red.CreatedAt >= nachalo);
        }

        if (filtri.Do is { } doKoga)
        {
            // Денят се брои ЦЯЛ: „до 23 декември“ включва поръчка от 23-ти в
            // 18:40. Филтър, който реже в полунощ, кара търговеца да избира
            // следващия ден, за да види днешния.
            var kray = new DateTimeOffset(
                doKoga.AddDays(1).ToDateTime(TimeOnly.MinValue),
                TimeSpan.Zero);

            zayavka = zayavka.Where(red => red.CreatedAt < kray);
        }

        var obshto = await zayavka.CountAsync(cancellationToken);

        var stranica = Math.Max(filtri.Page, 1);
        var golemina = Math.Clamp(filtri.PageSize, 1, 200);

        var redove = await zayavka
            .OrderByDescending(red => red.CreatedAt)
            .Skip((stranica - 1) * golemina)
            .Take(golemina)
            .Select(red => new OrderAdminRow(
                red.Id,
                red.Number,
                red.CreatedAt,
                red.CustomerName,
                red.Email,
                red.Phone,
                red.Status,
                red.PaymentState,
                red.ShippingName,
                red.PaymentName,
                red.Total,
                red.Items.Count,
                red.TrackingNumber))
            .ToListAsync(cancellationToken);

        return new OrderAdminPage(redove, obshto, stranica, golemina);
    }

    // --- Детайл ---------------------------------------------------------------

    public async Task<Result<OrderAdminDetail>> DetailAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var porachka = await _context.Orders
            .AsNoTracking()
            .Include(red => red.Items)
            .Include(red => red.StatusHistory)
            .Include(red => red.Notes)
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        return porachka is null
            ? Result<OrderAdminDetail>.Failure("order.not_found", "Няма такава поръчка.")
            : Result<OrderAdminDetail>.Success(await IzgledAsync(porachka, cancellationToken));
    }

    // --- Смяна на състоянието ---------------------------------------------------

    public Task<Result<OrderAdminDetail>> ChangeStatusAsync(
        Guid id,
        ChangeOrderStatusRequest request,
        CancellationToken cancellationToken = default) =>
        SmeniSastoyanieAsync(
            id,
            request.Status,
            request.Note,
            poIskaneNaKlienta: false,
            cancellationToken);

    public async Task<Result<OrderAdminDetail>> ChangePaymentStateAsync(
        Guid id,
        ChangePaymentStateRequest request,
        CancellationToken cancellationToken = default)
    {
        var porachka = await SledenaAsync(id, cancellationToken);

        if (porachka is null)
        {
            return Result<OrderAdminDetail>.Failure("order.not_found", "Няма такава поръчка.");
        }

        if (!PaymentStatus.Vsichki.Contains(request.PaymentState, StringComparer.Ordinal))
        {
            return Result<OrderAdminDetail>.Failure(
                "order.invalid_payment_state",
                "Непознато състояние на плащането.");
        }

        if (porachka.PaymentState == request.PaymentState)
        {
            return Result<OrderAdminDetail>.Success(await IzgledAsync(porachka, cancellationToken));
        }

        var predi = porachka.PaymentState;

        porachka.PaymentState = request.PaymentState;

        // Състоянието на ПЛАЩАНЕТО не влиза в дневника на състоянията: онзи
        // дневник разказва пътя на стоката и смесването на двете прави разказа
        // нечетим. Техническият запис остава в `AuditLogs` (Р158).
        _dnevnik.Add(
            AuditActions.OrderPaymentChanged,
            Order.AuditType,
            porachka.Id.ToString(),
            new { porachka.Number, Ot = predi, Kam = request.PaymentState, request.Note },
            _tekusht.UserId,
            _tekusht.Email);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<OrderAdminDetail>.Success(await IzgledAsync(porachka, cancellationToken));
    }

    // --- Товарителница -----------------------------------------------------------

    public async Task<Result<OrderAdminDetail>> SetTrackingAsync(
        Guid id,
        SetTrackingRequest request,
        CancellationToken cancellationToken = default)
    {
        var porachka = await SledenaAsync(id, cancellationToken);

        if (porachka is null)
        {
            return Result<OrderAdminDetail>.Failure("order.not_found", "Няма такава поръчка.");
        }

        var nomer = string.IsNullOrWhiteSpace(request.TrackingNumber)
            ? null
            : request.TrackingNumber.Trim();

        // Празен номер МАХА товарителницата: куриерът понякога дава нов, а
        // поле, което може само да се попълни, оставя стария завинаги. Но
        // изпратената поръчка не остава без номер — обещанието за
        // проследяване вече е дадено.
        if (nomer is null
            && porachka.Status is OrderStatus.Izpratena or OrderStatus.Dostavena)
        {
            return Result<OrderAdminDetail>.Failure(
                "order.tracking_required",
                "Изпратена поръчка не може да остане без номер на товарителница.");
        }

        porachka.TrackingNumber = nomer;

        if (!string.IsNullOrWhiteSpace(request.Carrier))
        {
            porachka.Carrier = request.Carrier.Trim();
        }

        _dnevnik.Add(
            AuditActions.OrderTracking,
            Order.AuditType,
            porachka.Id.ToString(),
            new { porachka.Number, TrackingNumber = nomer, porachka.Carrier },
            _tekusht.UserId,
            _tekusht.Email);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<OrderAdminDetail>.Success(await IzgledAsync(porachka, cancellationToken));
    }

    // --- Бележки --------------------------------------------------------------

    public async Task<Result<OrderAdminDetail>> AddNoteAsync(
        Guid id,
        AddOrderNoteRequest request,
        CancellationToken cancellationToken = default)
    {
        var porachka = await SledenaAsync(id, cancellationToken);

        if (porachka is null)
        {
            return Result<OrderAdminDetail>.Failure("order.not_found", "Няма такава поръчка.");
        }

        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return Result<OrderAdminDetail>.Failure(
                "order.note_empty",
                "Бележката не може да е празна.");
        }

        // През DbSet-а, по същата причина като при дневника на състоянията.
        _context.OrderNotes.Add(new OrderNote
        {
            Id = Guid.CreateVersion7(),
            OrderId = porachka.Id,
            Text = request.Text.Trim(),
            UserId = _tekusht.UserId,
            UserEmail = _tekusht.Email,
            CreatedAt = _clock.Now,
        });

        _dnevnik.Add(
            AuditActions.OrderNoteAdded,
            Order.AuditType,
            porachka.Id.ToString(),
            new { porachka.Number },
            _tekusht.UserId,
            _tekusht.Email);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<OrderAdminDetail>.Success(await IzgledAsync(porachka, cancellationToken));
    }

    // --- Отмяна от клиента -------------------------------------------------------

    public async Task<Result<bool>> CancelByCustomerAsync(
        string nomer,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var porachka = await _context.Orders
            .Include(red => red.Items)
            .FirstOrDefaultAsync(
                red => red.Number == nomer && red.UserId == userId,
                cancellationToken);

        if (porachka is null)
        {
            return Result<bool>.Failure("order.not_found", "Няма такава поръчка.");
        }

        var izhod = await SmeniSastoyanieAsync(
            porachka.Id,
            OrderStatus.Otkazana,
            "Отказана от клиента.",
            poIskaneNaKlienta: true,
            cancellationToken);

        return izhod.Succeeded
            ? Result<bool>.Success(true)
            : Result<bool>.Failure(izhod.Code ?? "order.not_found", izhod.Error ?? string.Empty);
    }

    // --- Общият път на прехода -----------------------------------------------------

    /// <summary>
    /// Проверява правилото, записва реда в дневника, връща наличността — в
    /// ЕДНА транзакция.
    ///
    /// Редът е нарочен: проверката е първа и е пълна, защото половин преход
    /// (сменено състояние без върната наличност) е по-лош от никакъв.
    /// </summary>
    private async Task<Result<OrderAdminDetail>> SmeniSastoyanieAsync(
        Guid id,
        string kam,
        string? belezhka,
        bool poIskaneNaKlienta,
        CancellationToken cancellationToken)
    {
        var porachka = await _context.Orders
            .Include(red => red.Items)
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (porachka is null)
        {
            return Result<OrderAdminDetail>.Failure("order.not_found", "Няма такава поръчка.");
        }

        if (!OrderStatus.Vsichki.Contains(kam, StringComparer.Ordinal))
        {
            return Result<OrderAdminDetail>.Failure(
                "order.invalid_transition",
                "Непознато състояние.");
        }

        var izhod = OrderWorkflow.Proveri(new PrehodFakti(
            porachka.Status,
            kam,
            !string.IsNullOrWhiteSpace(porachka.TrackingNumber),
            poIskaneNaKlienta));

        if (!izhod.Mozhe)
        {
            return Result<OrderAdminDetail>.Failure(izhod.Kod, izhod.Saobshtenie);
        }

        var sega = _clock.Now;
        var ot = porachka.Status;

        porachka.Status = kam;

        OtbelezhiDatata(porachka, kam, sega);

        if (kam == OrderStatus.Otkazana && !string.IsNullOrWhiteSpace(belezhka))
        {
            porachka.CancelReason = belezhka.Trim();
        }

        // Редът влиза през DbSet-а, не през `porachka.StatusHistory`: ключът е
        // зададен отвън (`Guid.CreateVersion7()`), а EF брои обект с готов ключ,
        // закачен за следена поръчка, за СЪЩЕСТВУВАЩ и прави UPDATE вместо
        // INSERT. Грешката се вижда чак при записа, като „засегнати 0 реда“.
        _context.OrderStatusHistory.Add(new OrderStatusChange
        {
            Id = Guid.CreateVersion7(),
            OrderId = porachka.Id,
            FromStatus = ot,
            ToStatus = kam,
            UserId = _tekusht.UserId,
            UserEmail = poIskaneNaKlienta ? porachka.Email : _tekusht.Email,
            Note = string.IsNullOrWhiteSpace(belezhka) ? null : belezhka.Trim(),
            CreatedAt = sega,
        });

        if (izhod.VrashtaNalichnost)
        {
            await VarniNalichnostAsync(porachka, kam, sega, cancellationToken);
        }

        if (izhod.PrashtaPismo)
        {
            await PuskaPismoAsync(porachka, kam, cancellationToken);
        }

        _dnevnik.Add(
            AuditActions.OrderStatusChanged,
            Order.AuditType,
            porachka.Id.ToString(),
            new { porachka.Number, Ot = ot, Kam = kam, Belezhka = belezhka, poIskaneNaKlienta },
            _tekusht.UserId,
            poIskaneNaKlienta ? porachka.Email : _tekusht.Email);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<OrderAdminDetail>.Success(await IzgledAsync(porachka, cancellationToken));
    }

    /// <summary>
    /// Писмото влиза в опашката ПРЕДИ `SaveChangesAsync` — със същата
    /// транзакция като смяната, която описва (правилото от Етап 12).
    ///
    /// Писмо, пуснато след записа, се праща и когато записът е паднал: клиентът
    /// чете „пратката тръгна“, а в панела поръчката още чака. Обратното —
    /// запис без писмо — е само мълчание, и то се поправя с второ натискане.
    /// </summary>
    private async Task PuskaPismoAsync(
        Order porachka,
        string kam,
        CancellationToken cancellationToken)
    {
        var shablon = await _context.SiteSettings
            .AsNoTracking()
            .Where(red => red.Key == ShopSettingKeys.ShablonZaProsledyavane)
            .Select(red => red.Value)
            .FirstOrDefaultAsync(cancellationToken);

        var pismo = OrderStatusEmail.Za(kam, new SastoyanieFakti(
            porachka.Number,
            porachka.CustomerName,
            _urls.Order(porachka.Number, porachka.AccessToken),
            porachka.TrackingNumber,
            ShopSettingKeys.Prosledyavane(shablon, porachka.TrackingNumber),
            porachka.CancelReason));

        if (pismo is null)
        {
            return;
        }

        _pisma.Enqueue(porachka.Email, pismo.Kind, pismo.Subject, pismo.HtmlBody, pismo.TextBody);
    }

    /// <summary>
    /// Датите на обработката. Пишат се ВЕДНЪЖ, при самия преход — това е
    /// причината да са колони, а не изчисление от историята.
    /// </summary>
    private static void OtbelezhiDatata(Order porachka, string kam, DateTimeOffset sega)
    {
        switch (kam)
        {
            case OrderStatus.Izpratena:
                porachka.ShippedAt = sega;
                break;

            case OrderStatus.Dostavena:
                porachka.DeliveredAt = sega;
                break;

            case OrderStatus.Otkazana:
                porachka.CancelledAt = sega;
                break;

            case OrderStatus.Vrasteno:
                porachka.ReturnedAt = sega;
                break;
        }
    }

    /// <summary>
    /// Връща бройките в склада и пише движение за всяка.
    ///
    /// Редовете се групират по вариант по същата причина като при свалянето:
    /// една писалка с две различни гравирания са два реда от поръчката, но
    /// един ред в склада.
    ///
    /// Вариант, изтрит от каталога, се прескача мълчаливо — няма къде да се
    /// върне, а отказът на цялата отмяна заради изтрит продукт би заключил
    /// поръчката завинаги.
    /// </summary>
    private async Task VarniNalichnostAsync(
        Order porachka,
        string kam,
        DateTimeOffset sega,
        CancellationToken cancellationToken)
    {
        var vid = kam == OrderStatus.Vrasteno
            ? StockMovementKind.Return
            : StockMovementKind.Cancel;

        var poVariant = porachka.Items
            .Where(red => red.ProductVariantId is not null)
            .GroupBy(red => red.ProductVariantId!.Value)
            .Select(grupa => new
            {
                Variant = grupa.Key,
                Kolichestvo = grupa.Sum(red => red.Quantity),
            })
            .ToList();

        foreach (var grupa in poVariant)
        {
            var variant = await _context.ProductVariants
                .FirstOrDefaultAsync(red => red.Id == grupa.Variant, cancellationToken);

            if (variant is null)
            {
                continue;
            }

            var izhod = StockMovementRules.Smetni(new DvizhenieFakti(
                vid,
                grupa.Kolichestvo,
                variant.Stock,
                null));

            if (!izhod.Valid)
            {
                continue;
            }

            variant.Stock = izhod.NalichnostSled;

            _context.StockMovements.Add(new StockMovement
            {
                Id = Guid.CreateVersion7(),
                ProductVariantId = variant.Id,
                Kind = vid,
                Quantity = izhod.Promyana,
                StockAfter = izhod.NalichnostSled,
                Reason = null,
                OrderId = porachka.Id,
                UserId = _tekusht.UserId,
                UserEmail = _tekusht.Email,
                CreatedAt = sega,
            });
        }
    }

    // --- Помощници --------------------------------------------------------------

    private Task<Order?> SledenaAsync(Guid id, CancellationToken cancellationToken) =>
        _context.Orders
            .Include(red => red.Items)
            .Include(red => red.Notes)
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

    private async Task<OrderAdminDetail> IzgledAsync(
        Order porachka,
        CancellationToken cancellationToken)
    {
        var istoriya = await _context.OrderStatusHistory
            .AsNoTracking()
            .Where(red => red.OrderId == porachka.Id)
            .OrderBy(red => red.CreatedAt)
            .ThenBy(red => red.Id)
            .Select(red => new OrderStatusEntry(
                red.Id,
                red.FromStatus,
                red.ToStatus,
                red.UserEmail,
                red.Note,
                red.CreatedAt))
            .ToListAsync(cancellationToken);

        var belezhki = await _context.OrderNotes
            .AsNoTracking()
            .Where(red => red.OrderId == porachka.Id)
            .OrderByDescending(red => red.CreatedAt)
            .ThenByDescending(red => red.Id)
            .Select(red => new OrderNoteView(red.Id, red.Text, red.UserEmail, red.CreatedAt))
            .ToListAsync(cancellationToken);

        var dvizheniya = await DvizheniyaAsync(porachka.Id, cancellationToken);

        var shablon = await _context.SiteSettings
            .AsNoTracking()
            .Where(red => red.Key == ShopSettingKeys.ShablonZaProsledyavane)
            .Select(red => red.Value)
            .FirstOrDefaultAsync(cancellationToken);

        var redove = porachka.Items
            .OrderBy(red => red.ProductName, StringComparer.Ordinal)
            .ThenBy(red => red.EngravingText, StringComparer.Ordinal)
            .Select(red => new OrderAdminItem(
                red.Id,
                red.ProductVariantId,
                red.ProductName,
                red.VariantLabel,
                red.Sku,
                red.ProductSlug,
                red.Quantity,
                red.UnitPrice,
                red.LineTotal,
                red.EngravingText,
                red.EngravingPrice))
            .ToList();

        return new OrderAdminDetail(
            new OrderAdminRow(
                porachka.Id,
                porachka.Number,
                porachka.CreatedAt,
                porachka.CustomerName,
                porachka.Email,
                porachka.Phone,
                porachka.Status,
                porachka.PaymentState,
                porachka.ShippingName,
                porachka.PaymentName,
                porachka.Total,
                redove.Count,
                porachka.TrackingNumber),
            redove,
            new OrderAdminSumi(
                porachka.Subtotal,
                porachka.Discount,
                porachka.ShippingCost,
                porachka.Total,
                porachka.NetAmount,
                porachka.TaxAmount,
                porachka.VatRate,
                porachka.CouponCode),
            new OrderAdminKlient(
                porachka.UserId,
                porachka.CustomerName,
                porachka.Email,
                porachka.Phone,
                porachka.WantsInvoice,
                porachka.CompanyName,
                porachka.VatNumber,
                porachka.CompanyDetails),
            new OrderAdminDostavka(
                porachka.ShippingCode,
                porachka.ShippingName,
                porachka.Carrier,
                porachka.OfficeLabel,
                porachka.City,
                porachka.Street,
                porachka.PostalCode,
                porachka.Note,
                porachka.DeliveryFrom,
                porachka.DeliveryTo,
                porachka.TrackingNumber,
                ShopSettingKeys.Prosledyavane(shablon, porachka.TrackingNumber),
                porachka.ShippedAt,
                porachka.DeliveredAt,
                porachka.CancelledAt,
                porachka.CancelReason,
                porachka.ReturnedAt),
            new OrderAdminPlashtane(
                porachka.PaymentCode,
                porachka.PaymentName,
                porachka.PaymentState,
                porachka.PaymentReference),
            istoriya,
            belezhki,
            dvizheniya,
            OrderStatusTransitions.Otvsyakade(porachka.Status),
            InvoiceNumber.Polaga(porachka.Status) ? InvoiceNumber.Ot(porachka.Number) : null);
    }

    /// <summary>
    /// Какво е направила тази поръчка със склада — за таба „Обработка“.
    ///
    /// Чете се от книгата, не се сглобява от редовете: редовете казват какво е
    /// поръчано, книгата — какво наистина е мръднало.
    /// </summary>
    private async Task<IReadOnlyList<OrderStockEntry>> DvizheniyaAsync(
        Guid porachka,
        CancellationToken cancellationToken)
    {
        var redove = await (
            from dvizhenie in _context.StockMovements.AsNoTracking()
            where dvizhenie.OrderId == porachka
            join variant in _context.ProductVariants.AsNoTracking()
                on dvizhenie.ProductVariantId equals variant.Id
            join produkt in _context.Products.AsNoTracking()
                on variant.ProductId equals produkt.Id
            orderby dvizhenie.CreatedAt descending, dvizhenie.Id descending
            select new
            {
                dvizhenie.Id,
                dvizhenie.Kind,
                dvizhenie.Quantity,
                dvizhenie.StockAfter,
                dvizhenie.CreatedAt,
                Variant = variant.Id,
                ProduktIme = produkt.Name,
                variant.Sku,
            }).ToListAsync(cancellationToken);

        var etiketi = await VariantLabels.ZaVariantiteAsync(
            _context,
            redove.Select(red => red.Variant).Distinct().ToList(),
            cancellationToken);

        return redove
            .Select(red => new OrderStockEntry(
                red.Id,
                red.Kind,
                red.Quantity,
                red.StockAfter,
                red.ProduktIme,
                etiketi.GetValueOrDefault(red.Variant),
                red.Sku,
                red.CreatedAt))
            .ToList();
    }
}
