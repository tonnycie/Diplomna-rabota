using Microsoft.EntityFrameworkCore;
using Pero.Application.Catalog;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Email;
using Pero.Application.Stock;
using Pero.Domain.Audit;
using Pero.Domain.Common;
using Pero.Domain.Orders;
using Pero.Domain.Settings;
using Pero.Domain.Shipping;
using Pero.Domain.Stock;

namespace Pero.Application.Orders;

/// <summary>
/// Обработката на поръчката (Етап 13).
///
/// Три неща държи заедно и затова е една услуга:
///
/// - **състоянието** — машината от Етап 12 (Р128) плюс какво ИЗИСКВА и какво
///   ПРАВИ всеки преход (`OrderWorkflow`);
/// - **склада** — отказът и връщането вдигат точно свалените бройки обратно, в
///   същата транзакция и с ред в книгата (Р206);
/// - **дневника** — всяка смяна оставя ред с автор и час.
///
/// Разделени, трите се разминават: поръчка, отказана без върната наличност, е
/// точно грешката, заради която складът получи книга.
/// </summary>
public class OrderAdminService : IOrderAdminService
{
    private readonly IPeroDbContext _context;
    private readonly StockLedger _kniga;
    private readonly ICurrentUser _tekusht;
    private readonly IEmailQueue _pisma;
    private readonly IAppUrls _urls;
    private readonly IAuditLog _dnevnik;
    private readonly IDateTime _clock;

    public OrderAdminService(
        IPeroDbContext context,
        StockLedger kniga,
        ICurrentUser tekusht,
        IEmailQueue pisma,
        IAppUrls urls,
        IAuditLog dnevnik,
        IDateTime clock)
    {
        _context = context;
        _kniga = kniga;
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

        // Кошчето е скриване (Р232): всичко по подразбиране го ИЗКЛЮЧВА, а
        // табът „Кошче“ показва само него. Трето състояние няма — поръчка или
        // се вижда навсякъде, или никъде.
        zayavka = filtri.Trashed
            ? zayavka.Where(red => red.TrashedAt != null)
            : zayavka.Where(red => red.TrashedAt == null);

        if (!string.IsNullOrWhiteSpace(filtri.Email))
        {
            // ТОЧНО съвпадение, не LIKE: филтърът „Клиент“ вече е избрал
            // човека и „ivan@” не бива да закачи „ivan@drugade“.
            var imeyl = filtri.Email.Trim();

            zayavka = zayavka.Where(red => red.Email == imeyl);
        }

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

        // Дните са БЪЛГАРСКИ (Д54, Р263): поръчка от 01:00 на 2 декември е от
        // 2 декември, макар по UTC да е още 1-ви. Иначе „Поръчки“ и „Анализи“
        // биха показали различни дни за една и съща нощна поръчка.
        if (filtri.Ot is { } ot)
        {
            var nachalo = ShopTime.StartOfDay(ot);

            zayavka = zayavka.Where(red => red.CreatedAt >= nachalo);
        }

        if (filtri.Do is { } doKoga)
        {
            // Денят се брои ЦЯЛ: „до 23 декември“ включва поръчка от 23-ти в
            // 18:40. Границата е полунощ СЛЕД него, без нея самата.
            var kray = ShopTime.StartOfDay(doKoga.AddDays(1));

            zayavka = zayavka.Where(red => red.CreatedAt < kray);
        }

        var obshto = await zayavka.CountAsync(cancellationToken);

        var stranica = Math.Max(filtri.Page, 1);
        var golemina = Math.Clamp(filtri.PageSize, 1, 200);

        // Невалидно поле значи подразбирането, не грешка: подредбата е
        // удобство на екрана, а екран, който пада заради стар запазен изглед,
        // е по-лош от екран с подразбиране.
        var podredena = (filtri.Sort, filtri.Desc) switch
        {
            (OrderSortFields.Total, true) => zayavka.OrderByDescending(red => red.Total),
            (OrderSortFields.Total, false) => zayavka.OrderBy(red => red.Total),
            (OrderSortFields.CreatedAt, false) => zayavka.OrderBy(red => red.CreatedAt),
            _ => zayavka.OrderByDescending(red => red.CreatedAt),
        };

        var redove = await podredena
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
                red.TrackingNumber,
                red.City,
                red.Street,
                red.PostalCode,
                red.OfficeLabel,
                // В СЪЩАТА заявка, не ред по ред (N+1): подзаявката се
                // превежда в корелиран COUNT и страницата остава една заявка.
                _context.Orders.Count(druga =>
                    druga.Email == red.Email
                    && druga.Status != OrderStatus.Otkazana
                    && druga.TrashedAt == null),
                red.TrashedAt != null))
            .ToListAsync(cancellationToken);

        return new OrderAdminPage(redove, obshto, stranica, golemina);
    }

    /// <summary>
    /// Един GROUP BY за всички числа, не осем заявки: отделните броения
    /// виждат базата в различни мигове и сборът им може да не излезе.
    /// </summary>
    public async Task<OrderAdminCounts> CountsAsync(CancellationToken cancellationToken = default)
    {
        var grupi = await _context.Orders
            .AsNoTracking()
            .GroupBy(red => new { red.Status, VKoshcheto = red.TrashedAt != null })
            .Select(grupa => new
            {
                grupa.Key.Status,
                grupa.Key.VKoshcheto,
                Broy = grupa.Count(),
            })
            .ToListAsync(cancellationToken);

        int Broy(string status) => grupi
            .Where(red => !red.VKoshcheto && red.Status == status)
            .Sum(red => red.Broy);

        var vKoshcheto = grupi.Where(red => red.VKoshcheto).Sum(red => red.Broy);

        return new OrderAdminCounts(
            All: grupi.Where(red => !red.VKoshcheto).Sum(red => red.Broy),
            New: Broy(OrderStatus.Nova),
            Accepted: Broy(OrderStatus.Prieta),
            Shipped: Broy(OrderStatus.Izpratena),
            Delivered: Broy(OrderStatus.Dostavena),
            Cancelled: Broy(OrderStatus.Otkazana),
            Returned: Broy(OrderStatus.Vrasteno),
            Trashed: vKoshcheto);
    }

    /// <summary>
    /// DISTINCT по имейл от САМИТЕ поръчки (решение 6): така попъпът хваща и
    /// гостите, които нямат профил. Името е от най-новата поръчка — човекът
    /// може да се е преименувал, а старото име само обърква търсещия.
    /// </summary>
    public async Task<IReadOnlyList<OrderCustomerRow>> CustomersAsync(
        string q,
        CancellationToken cancellationToken = default)
    {
        var duma = q.Trim();

        if (duma.Length == 0)
        {
            return [];
        }

        // Групите първо, имената после: „първият ред на групата по дата“ не
        // се превежда в SQL, а подзаявка на всеки от десетте реда е излишна.
        var grupi = await _context.Orders
            .AsNoTracking()
            .Where(red => red.TrashedAt == null
                && (EF.Functions.Like(red.CustomerName, $"%{duma}%")
                    || EF.Functions.Like(red.Email, $"%{duma}%")))
            .GroupBy(red => red.Email)
            .Select(grupa => new
            {
                Email = grupa.Key,

                // По правилото на „Купувал“ (Р234), за да съвпада с колоната.
                Orders = grupa.Count(red => red.Status != OrderStatus.Otkazana),
                Posledna = grupa.Max(red => red.CreatedAt),
            })
            .OrderByDescending(red => red.Orders)
            .ThenBy(red => red.Email)
            .Take(10)
            .ToListAsync(cancellationToken);

        if (grupi.Count == 0)
        {
            return [];
        }

        var imeyli = grupi.Select(red => red.Email).ToList();

        var imena = await _context.Orders
            .AsNoTracking()
            .Where(red => red.TrashedAt == null && imeyli.Contains(red.Email))
            .Select(red => new { red.Email, red.CustomerName, red.CreatedAt })
            .ToListAsync(cancellationToken);

        return grupi
            .Select(grupa => new OrderCustomerRow(
                // Името от НАЙ-НОВАТА поръчка: човекът може да се е преименувал,
                // а старото име само обърква търсещия.
                imena
                    .Where(red => red.Email == grupa.Email)
                    .OrderByDescending(red => red.CreatedAt)
                    .First()
                    .CustomerName,
                grupa.Email,
                grupa.Orders))
            .ToList();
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

    /// <summary>
    /// Платеното на куриера по тази поръчка (Р325): сменя се, защото върната пратка
    /// струва повече от изпратената. Дневникът е без числото (Р330).
    /// </summary>
    public async Task<Result<OrderAdminDetail>> SetCourierCostAsync(
        Guid id,
        SetCourierCostRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.CourierCost is { } kurier
            && (kurier < 0m || kurier > ShippingLimits.CenaMaks || !ShippingLimits.DoDvaZnaka(kurier)))
        {
            return Result<OrderAdminDetail>.Failure(
                "order.invalid_courier_cost",
                "Платеното на куриера е от 0 до 999,99 €, с до две цифри след запетаята.");
        }

        var porachka = await SledenaAsync(id, cancellationToken);

        if (porachka is null)
        {
            return Result<OrderAdminDetail>.Failure("order.not_found", "Няма такава поръчка.");
        }

        porachka.CourierCost = request.CourierCost;

        _dnevnik.Add(
            AuditActions.OrderCourierCost,
            Order.AuditType,
            porachka.Id.ToString(),
            new { porachka.Number, Izchisteno = request.CourierCost is null },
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

    // --- Масови действия (Етап 2) ---------------------------------------------------

    public async Task<Result<BulkOrderResult>> TrashAsync(
        BulkOrderIdsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (ProveriIds(request.Ids) is { } greshka)
        {
            return Result<BulkOrderResult>.Failure(greshka.Kod, greshka.Tekst);
        }

        var iskani = request.Ids.Distinct().ToList();

        var porachki = await _context.Orders
            .Where(red => iskani.Contains(red.Id))
            .ToListAsync(cancellationToken);

        var uspeli = new List<Guid>();
        var propusnati = NepoznatiteOt(iskani, porachki);

        foreach (var porachka in porachki)
        {
            if (porachka.TrashedAt != null)
            {
                propusnati.Add(new BulkOrderSkipped(
                    porachka.Id,
                    porachka.Number,
                    "Вече е в кошчето."));

                continue;
            }

            // Само скриване (Р232): статусът, складът и писмата не се пипат.
            porachka.TrashedAt = _clock.Now;

            // Историята на поръчката пази само статусни преходи (from → to),
            // а тук статус не се сменя — затова следата е в одитния дневник.
            _dnevnik.Add(
                AuditActions.OrderTrashed,
                Order.AuditType,
                porachka.Id.ToString(),
                new { porachka.Number },
                _tekusht.UserId,
                _tekusht.Email);

            uspeli.Add(porachka.Id);
        }

        // Един запис за всички: преместването не може да падне наполовина.
        await _context.SaveChangesAsync(cancellationToken);

        return Result<BulkOrderResult>.Success(new BulkOrderResult(uspeli, propusnati));
    }

    public async Task<Result<BulkOrderResult>> RestoreAsync(
        BulkOrderIdsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (ProveriIds(request.Ids) is { } greshka)
        {
            return Result<BulkOrderResult>.Failure(greshka.Kod, greshka.Tekst);
        }

        var iskani = request.Ids.Distinct().ToList();

        var porachki = await _context.Orders
            .Where(red => iskani.Contains(red.Id))
            .ToListAsync(cancellationToken);

        var uspeli = new List<Guid>();
        var propusnati = NepoznatiteOt(iskani, porachki);

        foreach (var porachka in porachki)
        {
            if (porachka.TrashedAt is null)
            {
                propusnati.Add(new BulkOrderSkipped(
                    porachka.Id,
                    porachka.Number,
                    "Не е в кошчето."));

                continue;
            }

            // Връща се В СТАТУСА си: кошчето не го е пипало, значи няма какво
            // да се възстановява освен видимостта.
            porachka.TrashedAt = null;

            _dnevnik.Add(
                AuditActions.OrderRestored,
                Order.AuditType,
                porachka.Id.ToString(),
                new { porachka.Number },
                _tekusht.UserId,
                _tekusht.Email);

            uspeli.Add(porachka.Id);
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<BulkOrderResult>.Success(new BulkOrderResult(uspeli, propusnati));
    }

    public async Task<Result<BulkOrderResult>> BulkStatusAsync(
        BulkOrderStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (ProveriIds(request.Ids) is { } greshka)
        {
            return Result<BulkOrderResult>.Failure(greshka.Kod, greshka.Tekst);
        }

        if (!OrderStatus.Vsichki.Contains(request.Status, StringComparer.Ordinal))
        {
            return Result<BulkOrderResult>.Failure(
                "order.invalid_transition",
                "Непознато състояние.");
        }

        // Двете не са масови НАРОЧНО (решение 3): „Изпратена“ иска
        // товарителница на всяка поръчка (Р128), „Върната“ — причина към
        // конкретната. Отказът е на цялата заявка, не per-order: менюто не
        // бива изобщо да ги предлага, значи такава заявка е грешка на клиента.
        if (request.Status is OrderStatus.Izpratena or OrderStatus.Vrasteno)
        {
            return Result<BulkOrderResult>.Failure(
                "order.bulk_status_not_allowed",
                request.Status == OrderStatus.Izpratena
                    ? "„Изпратена“ се отбелязва поръчка по поръчка — всяка иска своя товарителница."
                    : "„Върната“ се отбелязва поръчка по поръчка — връщането иска причина към конкретната.");
        }

        var iskani = request.Ids.Distinct().ToList();

        // Номерата се вземат отпред наведнъж: причината за пропуснат ред
        // трябва да изписва „№…“, а ядрото на прехода не ги връща.
        var pozanti = await _context.Orders
            .AsNoTracking()
            .Where(red => iskani.Contains(red.Id))
            .Select(red => new { red.Id, red.Number })
            .ToDictionaryAsync(red => red.Id, red => red.Number, cancellationToken);

        var uspeli = new List<Guid>();
        var propusnati = new List<BulkOrderSkipped>();

        foreach (var id in iskani)
        {
            if (!pozanti.TryGetValue(id, out var nomer))
            {
                propusnati.Add(new BulkOrderSkipped(id, "—", "Няма такава поръчка."));

                continue;
            }

            // Per-order през СЪЩОТО ядро като единичната смяна: складът,
            // историята, писмата и одитът се случват както при нея. Никакво
            // заобикаляне на Р128 — затова и отказите са със същите причини.
            var izhod = await PrehodAsync(
                id,
                request.Status,
                request.Note,
                poIskaneNaKlienta: false,
                cancellationToken);

            if (izhod.Succeeded)
            {
                uspeli.Add(id);
            }
            else
            {
                propusnati.Add(new BulkOrderSkipped(
                    id,
                    nomer,
                    izhod.Error ?? "Преходът не е разрешен."));
            }
        }

        return Result<BulkOrderResult>.Success(new BulkOrderResult(uspeli, propusnati));
    }

    private readonly record struct IdGreshka(string Kod, string Tekst);

    /// <summary>Празен списък е 400: заявка „за нищо“ е грешка на екрана.</summary>
    private static IdGreshka? ProveriIds(IReadOnlyList<Guid>? ids)
    {
        if (ids is null || ids.Count == 0)
        {
            return new IdGreshka("order.bulk_empty", "Избери поне една поръчка.");
        }

        if (ids.Count > 200)
        {
            return new IdGreshka(
                "order.bulk_too_many",
                "Най-много 200 поръчки наведнъж — колкото е и най-дългата страница.");
        }

        return null;
    }

    /// <summary>Непознатите ид-та — пропуснати, не грешка: колега може да е изтрил.</summary>
    private static List<BulkOrderSkipped> NepoznatiteOt(
        IReadOnlyList<Guid> iskani,
        IReadOnlyList<Order> namereni)
    {
        var ima = namereni.Select(red => red.Id).ToHashSet();

        return iskani
            .Where(id => !ima.Contains(id))
            .Select(id => new BulkOrderSkipped(id, "—", "Няма такава поръчка."))
            .ToList();
    }

    // --- Общият път на прехода -----------------------------------------------------

    /// <summary>
    /// Единичната смяна: ядрото плюс целия детайл за екрана. Масовата вика
    /// само ядрото — тя показва списък, не детайл.
    /// </summary>
    private async Task<Result<OrderAdminDetail>> SmeniSastoyanieAsync(
        Guid id,
        string kam,
        string? belezhka,
        bool poIskaneNaKlienta,
        CancellationToken cancellationToken)
    {
        var izhod = await PrehodAsync(id, kam, belezhka, poIskaneNaKlienta, cancellationToken);

        if (!izhod.Succeeded)
        {
            return Result<OrderAdminDetail>.Failure(
                izhod.Code ?? "order.invalid_transition",
                izhod.Error ?? string.Empty);
        }

        return Result<OrderAdminDetail>.Success(
            await IzgledAsync(izhod.Value!, cancellationToken));
    }

    /// <summary>
    /// Проверява правилото, записва реда в дневника, връща наличността — в
    /// ЕДНА транзакция.
    ///
    /// Редът е нарочен: проверката е първа и е пълна, защото половин преход
    /// (сменено състояние без върната наличност) е по-лош от никакъв.
    /// </summary>
    private async Task<Result<Order>> PrehodAsync(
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
            return Result<Order>.Failure("order.not_found", "Няма такава поръчка.");
        }

        // Поръчка в кошчето не се обработва: тя не се вижда никъде и смяна
        // „на сляпо“ би пратила писмо за документ, който никой не гледа.
        if (porachka.TrashedAt != null)
        {
            return Result<Order>.Failure(
                "order.trashed",
                "Поръчката е в кошчето. Първо я върни оттам.");
        }

        if (!OrderStatus.Vsichki.Contains(kam, StringComparer.Ordinal))
        {
            return Result<Order>.Failure(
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
            return Result<Order>.Failure(izhod.Kod, izhod.Saobshtenie);
        }

        var ot = porachka.Status;

        await using var tranzakciya = await _context.BeginTransactionAsync(cancellationToken);

        // Вариантите се заключват ПРЕДИ реда на поръчката. Включването на следене
        // върви в същия ред: държи варианта и пише движение към чакащата поръчка.
        // Обратният ред тук значи две заявки, които се чакат взаимно.
        if (izhod.VrashtaNalichnost)
        {
            await _kniga.ZaklyuchiVsichkiAsync(
                porachka.Items.Select(red => red.ProductVariantId).OfType<Guid>(),
                cancellationToken);
        }

        // Условието е по СТАРОТО състояние: двама служители, отказали една поръчка
        // едновременно, са минали проверката горе и двамата. Вторият засяга нула
        // реда и бройките не се връщат втори път.
        var smeneni = await _context.Orders
            .Where(red => red.Id == id && red.Status == ot)
            .ExecuteUpdateAsync(
                red => red.SetProperty(x => x.Status, kam), cancellationToken);

        if (smeneni == 0)
        {
            return Result<Order>.Failure(
                "order.invalid_transition",
                "Състоянието на поръчката вече е сменено. Презареди страницата.");
        }

        var sega = _clock.Now;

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
            await _kniga.VarniOtPorachkaAsync(
                porachka.Id,
                kam == OrderStatus.Vrasteno ? StockMovementKind.Return : StockMovementKind.Cancel,
                cancellationToken);
        }

        if (izhod.PrashtaPismo)
        {
            await PuskaPismoAsync(porachka, kam, belezhka, cancellationToken);
        }

        _dnevnik.Add(
            AuditActions.OrderStatusChanged,
            Order.AuditType,
            porachka.Id.ToString(),
            new { porachka.Number, Ot = ot, Kam = kam, Belezhka = belezhka, poIskaneNaKlienta },
            _tekusht.UserId,
            poIskaneNaKlienta ? porachka.Email : _tekusht.Email);

        await _context.SaveChangesAsync(cancellationToken);
        await tranzakciya.CommitAsync(cancellationToken);

        return Result<Order>.Success(porachka);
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
        string? belezhka,
        CancellationToken cancellationToken)
    {
        var shablon = await _context.SiteSettings
            .AsNoTracking()
            .Where(red => red.Key == ShopSettingKeys.ShablonZaProsledyavane)
            .Select(red => red.Value)
            .FirstOrDefaultAsync(cancellationToken);

        // Бележката на САМИЯ преход, не `CancelReason` от поръчката: при
        // връщане причината е в бележката, а полето пази само отказа.
        var prichina = string.IsNullOrWhiteSpace(belezhka) ? null : belezhka.Trim();

        var pismo = OrderStatusEmail.Za(kam, new SastoyanieFakti(
            porachka.Number,
            porachka.CustomerName,
            _urls.Order(porachka.Number, porachka.AccessToken),
            porachka.TrackingNumber,
            ShopSettingKeys.Prosledyavane(shablon, porachka.TrackingNumber),
            prichina));

        if (pismo is null)
        {
            return;
        }

        await _pisma.EnqueueAsync(
            porachka.Email,
            pismo.Kind,
            pismo.Subject,
            pismo.HtmlBody,
            pismo.TextBody,
            cancellationToken);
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

        // Броят за „Купувал“ — по правилото Р234, както в списъка.
        var broyNaKlienta = await _context.Orders
            .AsNoTracking()
            .CountAsync(
                red => red.Email == porachka.Email
                    && red.Status != OrderStatus.Otkazana
                    && red.TrashedAt == null,
                cancellationToken);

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
                porachka.TrackingNumber,
                porachka.City,
                porachka.Street,
                porachka.PostalCode,
                porachka.OfficeLabel,
                broyNaKlienta,
                porachka.TrashedAt != null),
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
                porachka.ReturnedAt,
                porachka.ShippingSurcharge,
                porachka.ShippingClassName,
                porachka.CourierCost),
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
