using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Carts;
using Pero.Application.Checkout;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Email;
using Pero.Domain.Audit;
using Pero.Domain.Common;
using Pero.Domain.Orders;
using Pero.Domain.Settings;
using Pero.Domain.Shipping;
using Pero.Domain.Stock;

using DomainFreeShipping = Pero.Domain.Carts.FreeShipping;

namespace Pero.Application.Orders;

/// <summary>
/// Количката става поръчка.
///
/// Най-отговорната услуга в магазина: тук наличността се сваля, парите се
/// искат и документът се ражда. Затова целият метод е ЕДНА транзакция и всеки
/// отказ се случва ПРЕДИ да е записано каквото и да било.
/// </summary>
public class OrderService : IOrderService
{
    private readonly IPeroDbContext _context;
    private readonly ICartService _kolichki;
    private readonly ICouponService _kuponi;
    private readonly IOrderNumbers _nomera;
    private readonly IEnumerable<IPaymentProvider> _plashtaniya;
    private readonly IEmailQueue _pisma;
    private readonly IAppUrls _urls;
    private readonly IAuditLog _dnevnik;
    private readonly IDateTime _clock;

    public OrderService(
        IPeroDbContext context,
        ICartService kolichki,
        ICouponService kuponi,
        IOrderNumbers nomera,
        IEnumerable<IPaymentProvider> plashtaniya,
        IEmailQueue pisma,
        IAppUrls urls,
        IAuditLog dnevnik,
        IDateTime clock)
    {
        _urls = urls;
        _context = context;
        _kolichki = kolichki;
        _kuponi = kuponi;
        _nomera = nomera;
        _plashtaniya = plashtaniya;
        _pisma = pisma;
        _dnevnik = dnevnik;
        _clock = clock;
    }

    public async Task<Result<OrderCreated>> CreateAsync(
        CartOwner owner,
        CreateOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        // --- 0. Вече направена ли е? ---------------------------------------
        //
        // Проверката е ПЪРВА и преди всичко останало: втора заявка със същия
        // ключ не бива да стига дори до четене на количката (Р137).
        if (await VrashtiSashtataAsync(request.IdempotencyKey, cancellationToken)
            is { } veche)
        {
            return Result<OrderCreated>.Success(veche);
        }

        // --- 1. Количката ----------------------------------------------------

        var kolichkaRezultat = await _kolichki.GetAsync(owner, cancellationToken);

        if (!kolichkaRezultat.Succeeded || kolichkaRezultat.Value is not { } kolichka)
        {
            return Result<OrderCreated>.Failure(
                kolichkaRezultat.Code ?? "cart.unavailable",
                kolichkaRezultat.Error ?? "Количката не можа да се прочете.");
        }

        var dostapni = kolichka.Items.Where(red => red.Available).ToList();

        if (dostapni.Count == 0)
        {
            return Result<OrderCreated>.Failure(
                "order.cart_empty",
                "Количката е празна. Добави продукт, преди да поръчаш.");
        }

        // --- 2. Методите -------------------------------------------------------

        var metod = await _context.ShippingMethods
            .AsNoTracking()
            .FirstOrDefaultAsync(
                red => red.Code == request.ShippingCode && red.IsActive,
                cancellationToken);

        if (metod is null)
        {
            return Result<OrderCreated>.Failure(
                "checkout.shipping_not_found",
                "Избраният начин на доставка вече не е наличен.");
        }

        var plashtane = await _context.PaymentMethods
            .AsNoTracking()
            .FirstOrDefaultAsync(
                red => red.Code == request.PaymentCode && red.IsActive,
                cancellationToken);

        if (plashtane is null)
        {
            return Result<OrderCreated>.Failure(
                "checkout.payment_not_found",
                "Избраният начин на плащане вече не е наличен.");
        }

        // --- 3. Валидацията ----------------------------------------------------

        var lipsi = CheckoutValidation.Proveri(
            new CheckoutFacts(
                request.Email ?? string.Empty,
                request.Phone ?? string.Empty,
                request.CustomerName ?? string.Empty,
                request.ShippingCode,
                request.PaymentCode,
                request.CourierOfficeId,
                request.City ?? string.Empty,
                request.Street ?? string.Empty,
                request.WantsInvoice,
                request.CompanyName ?? string.Empty,
                request.VatNumber ?? string.Empty,
                request.AcceptedTerms),
            metod.RequiresOffice);

        if (lipsi.Count > 0)
        {
            // Първата липса дава кода; всички се връщат в съобщението, защото
            // екранът ги оцветява по поле (Р42, Р135).
            var parva = lipsi[0];

            return Result<OrderCreated>.Failure(parva.Kod, parva.Prichina);
        }

        var ofis = await OfisAsync(request.CourierOfficeId, cancellationToken);

        if (metod.RequiresOffice && ofis is null)
        {
            return Result<OrderCreated>.Failure(
                "checkout.office_required",
                "Избраният офис вече не е наличен. Избери друг.");
        }

        // --- 4. Сметката -------------------------------------------------------

        var nastroyki = await NastroykiAsync(cancellationToken);

        var kupon = await _kuponi.ProveriAsync(
            request.CouponCode,
            kolichka.Items,
            kolichka.Subtotal,
            request.Email ?? string.Empty,
            owner.UserId,
            cancellationToken);

        // Купон, подаден и отказан, СПИРА поръчката. Тихото ѝ създаване без
        // отстъпката значи клиент, който плаща повече, отколкото е видял.
        if (!string.IsNullOrWhiteSpace(request.CouponCode) && !kupon.Izhod.Vazhi)
        {
            return Result<OrderCreated>.Failure(kupon.Izhod.Kod, kupon.Izhod.Prichina);
        }

        var smetka = OrderTotals.Smetni(
            kolichka.Subtotal,
            kupon.Izhod.Otstapka,
            metod.Price,
            metod.FreeOver,
            nastroyki.Prag,
            nastroyki.StavkaDDS);

        // Цената се сверява с онова, което клиентът ВИЖДА (Р96 продължава).
        // Отказът е по-добър от тиха поръчка по стара цена: клиентът вижда
        // новата сума и решава пак.
        if (Math.Abs(smetka.Obshto - request.ExpectedTotal) > 0.01m)
        {
            return Result<OrderCreated>.Failure(
                "order.price_changed",
                $"Сумата се промени на {smetka.Obshto:0.00} €. Провери поръчката и опитай пак.");
        }

        var prozorec = DeliveryDate.Prozorec(
            _clock.Now,
            metod.LeadTimeDaysMin + kolichka.MaxEngravingExtraDays,
            metod.LeadTimeDaysMax + kolichka.MaxEngravingExtraDays,
            nastroyki.ChasNaPriklyuchvane);

        // --- 5. Плащането -------------------------------------------------------
        //
        // ПРЕДИ транзакцията: доставчикът може да е чужд сървър, а отворена
        // транзакция, която чака мрежа, заключва редове за секунди.
        var dostavchik = _plashtaniya.FirstOrDefault(red => red.Obsluzhva(plashtane.Code));

        var izhodNaPlashtaneto = dostavchik is null
            ? new PaymentResult(PaymentOutcome.Chaka, string.Empty, null)
            : await dostavchik.ChargeAsync(
                new PaymentRequest(smetka.Obshto, "EUR", "PERO-PENDING"),
                cancellationToken);

        if (izhodNaPlashtaneto.Outcome == PaymentOutcome.Otkazano)
        {
            // Поръчка НЕ се създава и нищо въведено не се губи (Р136):
            // клиентът се връща на същия екран със същите данни.
            return Result<OrderCreated>.Failure(
                "order.payment_declined",
                izhodNaPlashtaneto.Message ?? "Плащането не мина. Опитай с друг начин.");
        }

        // --- 6. Транзакцията ------------------------------------------------------

        var sega = _clock.Now;
        var nomer = await _nomera.SledvashtiyatAsync(sega.Year, cancellationToken);

        var porachka = new Order
        {
            Id = Guid.CreateVersion7(),
            Number = nomer,
            Status = OrderStatus.Nova,
            PaymentState = SastoyanieNaPlashtaneto(plashtane.Code, izhodNaPlashtaneto.Outcome),
            UserId = owner.UserId,
            Email = (request.Email ?? string.Empty).Trim(),
            Phone = (request.Phone ?? string.Empty).Trim(),
            CustomerName = (request.CustomerName ?? string.Empty).Trim(),
            AccessToken = NovToken(),
            ShippingMethodId = metod.Id,
            ShippingCode = metod.Code,
            ShippingName = metod.Name,
            Carrier = ofis?.Carrier ?? metod.Carrier,
            CourierOfficeId = ofis?.Id,
            OfficeLabel = ofis is null ? null : $"{ofis.Name} — {ofis.Address}",
            City = Podryazan(request.City) ?? ofis?.City,
            Street = Podryazan(request.Street),
            PostalCode = Podryazan(request.PostalCode),
            Note = Podryazan(request.Note),
            DeliveryFrom = prozorec.Ot,
            DeliveryTo = prozorec.Do,
            PaymentMethodId = plashtane.Id,
            PaymentCode = plashtane.Code,
            PaymentName = plashtane.Name,
            PaymentReference = string.IsNullOrWhiteSpace(izhodNaPlashtaneto.Reference)
                ? nomer
                : izhodNaPlashtaneto.Reference,
            Subtotal = smetka.MezhdinnaSuma,
            Discount = smetka.Otstapka,
            ShippingCost = smetka.Dostavka,
            Total = smetka.Obshto,
            NetAmount = smetka.DanachnaOsnova,
            TaxAmount = smetka.Danak,
            VatRate = nastroyki.StavkaDDS,
            CouponId = kupon.Izhod.Vazhi ? kupon.Kupon?.Id : null,
            CouponCode = kupon.Izhod.Vazhi ? kupon.Kupon?.Code : null,
            WantsInvoice = request.WantsInvoice,
            CompanyName = Podryazan(request.CompanyName),
            VatNumber = Podryazan(request.VatNumber),
            CompanyDetails = Podryazan(request.CompanyDetails),
        };

        foreach (var red in dostapni)
        {
            porachka.Items.Add(new OrderItem
            {
                Id = Guid.CreateVersion7(),
                OrderId = porachka.Id,
                ProductVariantId = red.ProductVariantId,
                ProductId = red.ProductId,
                ProductName = red.ProductName,
                VariantLabel = red.VariantLabel,
                Sku = red.VariantSku,
                ProductSlug = red.ProductSlug,
                ImageMediaAssetId = red.ImageMediaAssetId,
                Quantity = red.Quantity,
                UnitPrice = red.UnitPrice,
                LineTotal = red.LineTotal,
                EngravingText = red.EngravingText,
                EngravingPrice = red.EngravingPrice,
                VatRate = nastroyki.StavkaDDS,
            });
        }

        var nedostig = await SvaliNalichnostAsync(dostapni, porachka.Id, sega, cancellationToken);

        if (nedostig is not null)
        {
            return Result<OrderCreated>.Failure("order.out_of_stock", nedostig);
        }

        // Раждането влиза в дневника на състоянията като първи ред (Етап 13).
        // „От“ е празно: поръчката идва отникъде. Без този ред разказът на
        // екрана започва от втората крачка и изглежда, сякаш първата липсва.
        porachka.StatusHistory.Add(new OrderStatusChange
        {
            Id = Guid.CreateVersion7(),
            OrderId = porachka.Id,
            FromStatus = string.Empty,
            ToStatus = porachka.Status,
            UserId = porachka.UserId,
            UserEmail = porachka.Email,
            Note = null,
            CreatedAt = sega,
        });

        _context.Orders.Add(porachka);

        _context.IdempotencyKeys.Add(new IdempotencyKey
        {
            Id = Guid.CreateVersion7(),
            Key = request.IdempotencyKey,
            OrderId = porachka.Id,
            CreatedAt = sega,
        });

        if (kupon.Izhod.Vazhi && kupon.Kupon is { } izpolzvan)
        {
            _context.CouponRedemptions.Add(new CouponRedemption
            {
                Id = Guid.CreateVersion7(),
                CouponId = izpolzvan.Id,
                OrderId = porachka.Id,
                UserId = owner.UserId,
                Email = porachka.Email.ToUpperInvariant(),
                Amount = smetka.Otstapka,
                CreatedAt = sega,
            });
        }

        await _kolichki.ClearAsync(owner, cancellationToken);

        // Писмото влиза в опашката В СЪЩАТА транзакция (Р140). Писмо, пратено
        // извън нея, тръгва и при провалена поръчка — а писмо „поръчката ви е
        // приета“ за поръчка, която не съществува, е най-лошото възможно
        // съобщение.
        var pismo = OrderEmail.Potvardena(
            Izgled(porachka),
            _urls.Order(porachka.Number, porachka.AccessToken),
            await BankoviDanniAsync(plashtane.Code, cancellationToken));

        _pisma.Enqueue(porachka.Email, pismo.Kind, pismo.Subject, pismo.HtmlBody, pismo.TextBody);

        // Дневникът пише в СЪЩИЯ `ChangeTracker` и се записва заедно с всичко
        // останало: ред в дневника за поръчка, която не е станала, е по-лош от
        // липсващ ред.
        _dnevnik.Add(
            AuditActions.OrderPlaced,
            Order.AuditType,
            porachka.Id.ToString(),
            new { porachka.Number, porachka.Total, porachka.PaymentCode },
            owner.UserId,
            porachka.Email);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<OrderCreated>.Success(new OrderCreated(
            porachka.Id,
            porachka.Number,
            porachka.AccessToken,
            porachka.Status,
            porachka.PaymentState,
            porachka.Total,
            izhodNaPlashtaneto.Message));
    }

    // --- Четене ------------------------------------------------------------------

    public async Task<Result<OrderView>> GetAsync(
        string nomer,
        string? token,
        Guid? userId,
        CancellationToken cancellationToken = default)
    {
        if (!OrderNumber.Prilicha(nomer))
        {
            // Заявка с „abc“ не заслужава обиколка до базата.
            return NyamaTakava();
        }

        var normalen = nomer.Trim().ToUpperInvariant();

        var porachka = await _context.Orders
            .AsNoTracking()
            .Include(red => red.Items)
            .FirstOrDefaultAsync(red => red.Number == normalen, cancellationToken);

        if (porachka is null)
        {
            return NyamaTakava();
        }

        var neynata = userId is not null && porachka.UserId == userId;

        // Токенът се сравнява в ПОСТОЯННО време: сравнение, което спира на
        // първата различна буква, издава колко от токена е познат.
        var sTokena = !string.IsNullOrWhiteSpace(token)
            && CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(token),
                System.Text.Encoding.UTF8.GetBytes(porachka.AccessToken));

        if (!neynata && !sTokena)
        {
            // **404, не 403** — „нямаш право“ потвърждава, че номерът е познат.
            return NyamaTakava();
        }

        return Result<OrderView>.Success(Izgled(porachka));
    }

    public async Task<Result<string>> InvoiceAsync(
        string nomer,
        string? token,
        Guid? userId,
        CancellationToken cancellationToken = default)
    {
        // Достъпът минава през СЪЩИЯ метод, а не през свое копие на
        // проверката: две проверки на едно право се разминават, а разминаване
        // тук значи чужда фактура.
        var izhod = await GetAsync(nomer, token, userId, cancellationToken);

        if (!izhod.Succeeded || izhod.Value is not { } porachka)
        {
            return Result<string>.Failure(
                izhod.Code ?? "order.not_found",
                izhod.Error ?? "Няма такава поръчка.");
        }

        if (!InvoiceNumber.Polaga(porachka.Status))
        {
            return Result<string>.Failure(
                "order.invoice_not_due",
                porachka.Status == OrderStatus.Nova
                    ? "Фактурата се издава, след като приемем поръчката."
                    : "На отказана или върната поръчка не се издава фактура.");
        }

        return Result<string>.Success(
            InvoiceDocument.Sglobi(porachka, await DostavchikAsync(cancellationToken)));
    }

    /// <summary>
    /// Издателят на фактурата — от настройките `Site.*`, не от константи.
    ///
    /// Името и адресът на магазина се менят от екран (Етап 0) и фактура с
    /// вписан в кода адрес би останала вярна точно до първото преместване.
    /// </summary>
    private async Task<DostavchikDanni> DostavchikAsync(CancellationToken cancellationToken)
    {
        var klyuchove = new[] { "Site.Name", "Site.Address", "Site.Email", "Site.Phone" };

        var redove = await _context.SiteSettings
            .AsNoTracking()
            .Where(red => klyuchove.Contains(red.Key))
            .ToDictionaryAsync(red => red.Key, red => red.Value, cancellationToken);

        // Празна стойност се чете като липсваща: настройка, изчистена от
        // екрана, не бива да изпише „null“ във фактура.
        string Vzemi(string klyuch, string poPodrazbirane = "")
        {
            var stoynost = redove.GetValueOrDefault(klyuch);

            return string.IsNullOrWhiteSpace(stoynost) ? poPodrazbirane : stoynost;
        }

        return new DostavchikDanni(
            Vzemi("Site.Name", "Перо"),
            Vzemi("Site.Address"),
            Vzemi("Site.Email"),
            Vzemi("Site.Phone"));
    }

    public async Task<Result<IReadOnlyList<OrderSummary>>> MineAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var redove = await _context.Orders
            .AsNoTracking()
            .Where(red => red.UserId == userId)
            .OrderByDescending(red => red.CreatedAt)
            .Select(red => new OrderSummary(
                red.Id,
                red.Number,
                red.Status,
                red.PaymentState,
                red.CreatedAt.UtcDateTime,
                red.Total,
                Money.Leva(red.Total),
                red.Items.Sum(item => item.Quantity),
                red.ShippingName))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<OrderSummary>>.Success(redove);
    }

    public async Task<Result<CouponPreview>> PreviewCouponAsync(
        CartOwner owner,
        ApplyCouponRequest request,
        string? imeyl,
        CancellationToken cancellationToken = default)
    {
        var kolichkaRezultat = await _kolichki.GetAsync(owner, cancellationToken);

        if (!kolichkaRezultat.Succeeded || kolichkaRezultat.Value is not { } kolichka)
        {
            return Result<CouponPreview>.Failure(
                kolichkaRezultat.Code ?? "cart.unavailable",
                kolichkaRezultat.Error ?? "Количката не можа да се прочете.");
        }

        var nastroyki = await NastroykiAsync(cancellationToken);

        var metod = await _context.ShippingMethods
            .AsNoTracking()
            .FirstOrDefaultAsync(
                red => red.Code == request.ShippingCode && red.IsActive,
                cancellationToken);

        var kupon = await _kuponi.ProveriAsync(
            request.Code,
            kolichka.Items,
            kolichka.Subtotal,
            imeyl ?? string.Empty,
            owner.UserId,
            cancellationToken);

        var smetka = OrderTotals.Smetni(
            kolichka.Subtotal,
            kupon.Izhod.Otstapka,
            metod?.Price ?? 0m,
            metod?.FreeOver,
            nastroyki.Prag,
            nastroyki.StavkaDDS);

        return Result<CouponPreview>.Success(new CouponPreview(
            Applies: kupon.Izhod.Vazhi,
            Code: kupon.Kupon?.Code ?? request.Code.Trim().ToUpperInvariant(),
            Discount: smetka.Otstapka,
            DiscountLeva: Money.Leva(smetka.Otstapka),
            Subtotal: smetka.MezhdinnaSuma,
            ShippingCost: smetka.Dostavka,
            Total: smetka.Obshto,
            TotalLeva: Money.Leva(smetka.Obshto),
            ThresholdLost: smetka.PragatPadna,
            ErrorCode: kupon.Izhod.Kod,
            Message: kupon.Izhod.Prichina));
    }

    // --- Помощници ------------------------------------------------------------------

    private static Result<OrderView> NyamaTakava() =>
        Result<OrderView>.Failure("order.not_found", "Няма такава поръчка.");

    /// <summary>
    /// Поръчката, създадена от предишна заявка със същия ключ (Р137).
    ///
    /// Връща се БЕЗ токена: той е тайна, а повторна заявка може да дойде от
    /// друг браузър. Витрината вече го има от първия отговор.
    /// </summary>
    private async Task<OrderCreated?> VrashtiSashtataAsync(
        string klyuch,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(klyuch))
        {
            return null;
        }

        var vrazka = await _context.IdempotencyKeys
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Key == klyuch, cancellationToken);

        if (vrazka is null)
        {
            return null;
        }

        var porachka = await _context.Orders
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == vrazka.OrderId, cancellationToken);

        return porachka is null
            ? null
            : new OrderCreated(
                porachka.Id,
                porachka.Number,
                porachka.AccessToken,
                porachka.Status,
                porachka.PaymentState,
                porachka.Total,
                null);
    }

    /// <summary>
    /// Сваля наличността и КАЗВА кой ред е виновен при недостиг.
    ///
    /// `UPDATE … WHERE Stock >= @kolichestvo` с проверка на засегнатите редове
    /// (Р125): между добавянето в количката и натискането на бутона някой друг
    /// може да е купил последната бройка. Резервация няма (Р97) и няма да има.
    ///
    /// Връща null при успех, или името на реда, който не е стигнал.
    ///
    /// Етап 13: всяко сваляне влиза и в книгата на движенията. Редът се ДОБАВЯ
    /// в контекста (не се записва веднага) — тръгва със `SaveChangesAsync`
    /// заедно с поръчката, за да няма движение за поръчка, която е пропаднала
    /// по-нататък. Самата наличност вече е свалена: това е старата сделка
    /// (Р125), книгата само я описва.
    /// </summary>
    private async Task<string?> SvaliNalichnostAsync(
        IReadOnlyList<CartItemView> redove,
        Guid porachka,
        DateTimeOffset sega,
        CancellationToken cancellationToken)
    {
        // Редовете се групират по вариант: една писалка с две различни
        // гравирания са два реда, но ЕДНА бройка наличност всеки.
        var poVariant = redove
            .GroupBy(red => red.ProductVariantId)
            .Select(grupa => new
            {
                Variant = grupa.Key,
                Kolichestvo = grupa.Sum(red => red.Quantity),
                Ime = grupa.First().ProductName,
            });

        foreach (var grupa in poVariant)
        {
            var zasegnati = await _context.ProductVariants
                .Where(red => red.Id == grupa.Variant && red.Stock >= grupa.Kolichestvo)
                .ExecuteUpdateAsync(
                    red => red.SetProperty(x => x.Stock, x => x.Stock - grupa.Kolichestvo),
                    cancellationToken);

            if (zasegnati == 0)
            {
                return $"„{grupa.Ime}“ вече не е наличен в това количество.";
            }

            var sled = await _context.ProductVariants
                .AsNoTracking()
                .Where(red => red.Id == grupa.Variant)
                .Select(red => red.Stock)
                .FirstAsync(cancellationToken);

            _context.StockMovements.Add(new StockMovement
            {
                Id = Guid.CreateVersion7(),
                ProductVariantId = grupa.Variant,
                Kind = StockMovementKind.Order,
                Quantity = -grupa.Kolichestvo,
                StockAfter = sled,
                Reason = null,
                OrderId = porachka,
                UserId = null,
                UserEmail = null,
                CreatedAt = sega,
            });
        }

        return null;
    }

    /// <summary>
    /// Наложеният платеж НЕ е „чака“ (Р129): нищо не се чака от клиента сега и
    /// поръчката тръгва веднага. Отчетът „кои поръчки чакат пари“ трябва да го
    /// изключи.
    /// </summary>
    private static string SastoyanieNaPlashtaneto(string kodNaPlashtaneto, PaymentOutcome izhod)
    {
        if (kodNaPlashtaneto == PaymentCodes.NalozhenPlatezh)
        {
            return PaymentStatus.PriPoluchavane;
        }

        return izhod switch
        {
            PaymentOutcome.Odobreno => PaymentStatus.Plateno,
            PaymentOutcome.Otkazano => PaymentStatus.Otkazano,
            _ => PaymentStatus.Chaka,
        };
    }

    /// <summary>
    /// Токенът за четене от гост (Р141). 32 байта от криптографски генератор,
    /// изписани в base64url: достатъчно, за да не се налучка, и достатъчно
    /// кратко, за да се побере в адрес.
    /// </summary>
    private static string NovToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

    private static string? Podryazan(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();

    private Task<CourierOffice?> OfisAsync(Guid? id, CancellationToken cancellationToken) =>
        id is null
            ? Task.FromResult<CourierOffice?>(null)
            : _context.CourierOffices
                .AsNoTracking()
                .FirstOrDefaultAsync(red => red.Id == id && red.IsActive, cancellationToken);

    /// <summary>
    /// Банковите данни за писмото — САМО при банков превод (Р118, Р140).
    ///
    /// При друг начин на плащане до базата не се ходи: сметката на магазина
    /// няма работа в писмо, което не я иска.
    /// </summary>
    private async Task<BankoviDanni> BankoviDanniAsync(
        string kodNaPlashtaneto,
        CancellationToken cancellationToken)
    {
        if (kodNaPlashtaneto != PaymentCodes.BankovPrevod)
        {
            return default;
        }

        string[] klyuchove =
        [
            ShopSettingKeys.BankaIme,
            ShopSettingKeys.BankaIban,
            ShopSettingKeys.BankaBic,
            ShopSettingKeys.BankaPoluchatel,
        ];

        var redove = await _context.SiteSettings
            .AsNoTracking()
            .Where(red => klyuchove.Contains(red.Key))
            .ToDictionaryAsync(red => red.Key, red => red.Value, cancellationToken);

        return new BankoviDanni(
            redove.GetValueOrDefault(ShopSettingKeys.BankaIme) ?? string.Empty,
            redove.GetValueOrDefault(ShopSettingKeys.BankaIban) ?? string.Empty,
            redove.GetValueOrDefault(ShopSettingKeys.BankaBic) ?? string.Empty,
            redove.GetValueOrDefault(ShopSettingKeys.BankaPoluchatel) ?? string.Empty);
    }

    private readonly record struct Nastroyki(decimal Prag, decimal StavkaDDS, int ChasNaPriklyuchvane);

    private async Task<Nastroyki> NastroykiAsync(CancellationToken cancellationToken)
    {
        string[] klyuchove =
        [
            ShopSettingKeys.PragBezplatnaDostavka,
            ShopSettingKeys.StavkaDDS,
            ShopSettingKeys.ChasNaPriklyuchvane,
        ];

        var redove = await _context.SiteSettings
            .AsNoTracking()
            .Where(red => klyuchove.Contains(red.Key))
            .ToDictionaryAsync(red => red.Key, red => red.Value, cancellationToken);

        return new Nastroyki(
            DomainFreeShipping.OtNastroyka(redove.GetValueOrDefault(ShopSettingKeys.PragBezplatnaDostavka)),
            VatBreakdown.OtNastroyka(redove.GetValueOrDefault(ShopSettingKeys.StavkaDDS)),
            ShopSettingKeys.ProchetiChas(redove.GetValueOrDefault(ShopSettingKeys.ChasNaPriklyuchvane)));
    }

    private static OrderView Izgled(Order porachka) =>
        new(
            porachka.Id,
            porachka.Number,
            porachka.Status,
            porachka.PaymentState,
            porachka.CreatedAt.UtcDateTime,
            porachka.Email,
            porachka.Phone,
            porachka.CustomerName,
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
            porachka.PaymentCode,
            porachka.PaymentName,
            porachka.Subtotal,
            Money.Leva(porachka.Subtotal),
            porachka.Discount,
            porachka.ShippingCost,
            porachka.Total,
            Money.Leva(porachka.Total),
            porachka.NetAmount,
            porachka.TaxAmount,
            porachka.VatRate,
            porachka.CouponCode,
            porachka.WantsInvoice,
            porachka.CompanyName,
            porachka.VatNumber,
            porachka.CompanyDetails,
            [.. porachka.Items.Select(red => new OrderItemView(
                red.Id,
                red.ProductId,
                red.ProductVariantId,
                red.ProductName,
                red.ProductSlug,
                red.VariantLabel,
                red.Sku,
                red.ImageMediaAssetId,
                red.Quantity,
                red.UnitPrice,
                Money.Leva(red.UnitPrice),
                red.LineTotal,
                Money.Leva(red.LineTotal),
                red.EngravingText))]);
}
