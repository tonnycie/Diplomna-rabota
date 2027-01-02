using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Carts;
using Pero.Application.Checkout;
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

using DomainFreeShipping = Pero.Domain.Carts.FreeShipping;

namespace Pero.Application.Orders;

/// <summary>
/// Количката става поръчка.
///
/// Най-отговорната услуга в магазина: тук наличността се сваля, парите се
/// искат и документът се ражда. Всичко записано е в ЕДНА изрична транзакция:
/// отказ вътре в нея връща и вече свалените бройки (Р206).
/// </summary>
public class OrderService : IOrderService
{
    private readonly IPeroDbContext _context;
    private readonly ICartService _kolichki;
    private readonly ICouponService _kuponi;
    private readonly IOrderNumbers _nomera;
    private readonly StockLedger _kniga;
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
        StockLedger kniga,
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
        _kniga = kniga;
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

        var rezultat = await NapraviAsync(owner, request, cancellationToken);

        // Втората от две еднакви заявки често е отказана точно защото първата е
        // минала: количката вече е празна или последната бройка е взета. Отговорът
        // тогава е приетата поръчка. Иначе двойно натискане казва „няма наличност“
        // на човек, който вече я е купил.
        return !rezultat.Succeeded
            && await VrashtiSashtataAsync(request.IdempotencyKey, cancellationToken)
                is { } priemata
                    ? Result<OrderCreated>.Success(priemata)
                    : rezultat;
    }

    private async Task<Result<OrderCreated>> NapraviAsync(
        CartOwner owner,
        CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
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

        // Офис и от списъка, и от картата: не е ясно кой е изборът, а грешен офис
        // на товарителницата е пратка, която се връща.
        if (request.CourierOfficeId is not null && request.CarrierOffice is not null)
        {
            return Result<OrderCreated>.Failure(
                "checkout.office_ambiguous",
                "Избран е офис и от картата, и от списъка. Избери го още веднъж.");
        }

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
                request.AcceptedTerms,
                request.CarrierOffice is not null),
            metod.RequiresOffice);

        if (lipsi.Count > 0)
        {
            // Първата липса дава кода; всички се връщат в съобщението, защото
            // екранът ги оцветява по поле (Р42, Р135).
            var parva = lipsi[0];

            return Result<OrderCreated>.Failure(parva.Kod, parva.Prichina);
        }

        // Адресът и офисът не се смесват (Р247). Метод без офис ПРЕНЕБРЕГВА
        // офиса от заявката — и от списъка, и от картата: стар избор, останал
        // след смяна на метода, иначе слага офис на товарителница до адрес (Н1).
        var otKartata = metod.RequiresOffice && request.CarrierOffice is { } izbran
            ? MapOfficeRules.Normalizirai(new MapOffice(
                izbran.Carrier ?? string.Empty,
                izbran.Code ?? string.Empty,
                izbran.Name ?? string.Empty,
                izbran.IsAutomat,
                izbran.City ?? string.Empty,
                izbran.Address ?? string.Empty))
            : null;

        // Данните идват от чужда страница през браузъра (Р316): таваните и
        // знаците се проверяват тук, не само на екрана.
        if (otKartata is not null && !MapOfficeRules.Validen(otKartata))
        {
            return Result<OrderCreated>.Failure(
                "checkout.office_invalid",
                "Данните за офиса от картата не са пълни. Избери офиса от картата още веднъж.");
        }

        var ofis = metod.RequiresOffice && otKartata is null
            ? await OfisAsync(request.CourierOfficeId, cancellationToken)
            : null;

        if (metod.RequiresOffice && ofis is null && otKartata is null)
        {
            return Result<OrderCreated>.Failure(
                "checkout.office_required",
                "Избраният офис вече не е наличен. Избери друг.");
        }

        // Същото правило като в търсачката (Р240) — и за офиса от картата:
        // `office` не приема автомат, `locker` — гише, а метод с превозвач — чужд офис.
        var podhozhda = ofis is not null
            ? OfficeRules.Podhozhda(metod.Code, metod.Carrier, ofis.Carrier, ofis.IsAutomat)
            : otKartata is null || MapOfficeRules.Podhozhda(metod.Code, metod.Carrier, otKartata);

        if (!podhozhda)
        {
            return Result<OrderCreated>.Failure(
                "checkout.office_mismatch",
                "Избраният офис не върви с този начин на доставка. Избери друг.");
        }

        // Автоматът не приема пари, какъвто и да е кодът на метода (Р241).
        var kamAvtomat = ofis?.IsAutomat ?? otKartata?.IsAutomat;

        if (kamAvtomat is { } avtomat
            && PaymentCompatibility.Prichina(plashtane.Code, metod.Code, avtomat) is { } nevarvi)
        {
            return Result<OrderCreated>.Failure("checkout.incompatible_payment", nevarvi);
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

        // Надбавката на класа — от същата количка и по същото правило като
        // изгледа на чекаута (Р319): иначе видяната сума не би съвпаднала.
        var smetka = OrderTotals.Smetni(
            kolichka.Subtotal,
            kupon.Izhod.Otstapka,
            metod.Price,
            metod.FreeOver,
            nastroyki.Prag,
            nastroyki.StavkaDDS,
            kolichka.Surcharge);

        // Цената се сверява с онова, което клиентът ВИЖДА (Р96 продължава), до
        // стотинка (Р248): допускът от 0,01 € пускаше 51,99 € при видяни 51,98.
        // Закръглянето поема само опашката на числата от браузъра
        // (`51.980000000000004`), не истинска разлика.
        if (Math.Round(request.ExpectedTotal, 2, MidpointRounding.AwayFromZero) != smetka.Obshto)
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

        // --- 5. Наличността, преди парите ---------------------------------------

        var poVariant = Saberi(dostapni);

        // Доставната цена се преписва в деня на продажбата (Р327) — чете се тук,
        // не минава през количката: количката е публична, цената не е (Р330).
        var idtaNaVariantite = dostapni.Select(red => red.ProductVariantId).Distinct().ToList();
        var dostavni = await _context.ProductVariants
            .AsNoTracking()
            .Where(variant => idtaNaVariantite.Contains(variant.Id))
            .Select(variant => new { variant.Id, variant.CostPrice })
            .ToDictionaryAsync(variant => variant.Id, variant => variant.CostPrice, cancellationToken);

        if (await NedostigAsync(poVariant, cancellationToken) is { } lipsva)
        {
            return Result<OrderCreated>.Failure("order.out_of_stock", lipsva);
        }

        // --- 6. Плащането -------------------------------------------------------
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

        // --- 7. Номерът --------------------------------------------------------------
        //
        // Преди транзакцията нарочно: броячът е един ред за цялата година и вътре
        // в нея би бил заключен до края ѝ. Пропуснат номер при отказ е приемлив,
        // чакащи една друга поръчки не са.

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
            // Превозвачът е на офиса, а без офис — на метода. При офис градът
            // е НЕГОВИЯТ, не написаното в търсачката („Плов“), а улица и
            // пощенски код не се пазят: те биха били от запазен адрес, който
            // пратката не вижда (Р247, Н3).
            //
            // Офисът от картата е стойности (Р316): превозвачът, текстът с номера
            // и градът; ид-то на локален офис, улицата и кодът са празни.
            Carrier = ofis?.Carrier ?? otKartata?.Carrier ?? metod.Carrier,
            CourierOfficeId = ofis?.Id,
            OfficeLabel = ofis is not null
                ? $"{ofis.Name} — {ofis.Address}"
                : otKartata is not null ? MapOfficeRules.Tekst(otKartata) : null,
            OfficeCode = otKartata?.Code,
            City = ofis?.City ?? otKartata?.City ?? Podryazan(request.City),
            Street = ofis is null && otKartata is null ? Podryazan(request.Street) : null,
            PostalCode = ofis is null && otKartata is null ? Podryazan(request.PostalCode) : null,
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

            // Реално платената надбавка — вътре в `ShippingCost`; нула при
            // безплатна доставка (Р320). Името е стойност (Р122).
            ShippingSurcharge = smetka.Nadbavka,
            ShippingClassName = smetka.Nadbavka > 0m ? kolichka.SurchargeName : null,

            // Платеното на куриера — от метода, в деня на поръчката (Р325).
            CourierCost = metod.CourierCost,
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
                UnitCost = dostavni.GetValueOrDefault(red.ProductVariantId),
            });
        }

        // --- 8. Транзакцията ------------------------------------------------------------
        //
        // Бройките, поръчката, движенията, купонът, ключът, количката, писмото и
        // дневникът: всичко или нищо. Излизане без `CommitAsync` я връща цялата.

        await using var tranzakciya = await _context.BeginTransactionAsync(cancellationToken);

        foreach (var red in poVariant)
        {
            // Между добавянето в количката и натискането на бутона някой друг може
            // да е купил последната бройка (Р125). Резервация няма (Р97).
            if (!await _kniga.VzemiZaPorachkaAsync(
                red.Variant, red.Kolichestvo, porachka.Id, cancellationToken))
            {
                return Result<OrderCreated>.Failure("order.out_of_stock", NeStiga(red));
            }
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

        // Писмото влиза в опашката В СЪЩАТА транзакция (Р140). Писмо, пратено
        // извън нея, тръгва и при провалена поръчка — а писмо „поръчката ви е
        // приета“ за поръчка, която не съществува, е най-лошото възможно
        // съобщение.
        var pismo = OrderEmail.Potvardena(
            Izgled(porachka),
            _urls.Order(porachka.Number, porachka.AccessToken),
            await BankoviDanniAsync(plashtane.Code, cancellationToken));

        await _pisma.EnqueueAsync(porachka.Email, pismo.Kind, pismo.Subject, pismo.HtmlBody, pismo.TextBody, cancellationToken);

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

        try
        {
            // Изчистването на количката записва и всичко натрупано дотук.
            await _kolichki.ClearAsync(owner, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
            await tranzakciya.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Уникалният ключ спира втората от две едновременни заявки (Р137). Първо
            // се връща всичко, после се пита чия е поръчката: ако няма такава,
            // грешката е друга и не бива да се крие.
            await tranzakciya.RollbackAsync(cancellationToken);

            if (await VrashtiSashtataAsync(request.IdempotencyKey, cancellationToken)
                is { } priemata)
            {
                return Result<OrderCreated>.Success(priemata);
            }

            throw;
        }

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
            nastroyki.StavkaDDS,
            kolichka.Surcharge);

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
            Message: kupon.Izhod.Prichina,
            VatAmount: smetka.Danak));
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

    private sealed record PoVariant(Guid Variant, int Kolichestvo, string Ime);

    /// <summary>
    /// Редовете, събрани по вариант: една писалка с две различни гравирания са
    /// два реда, но един запас.
    ///
    /// Редът е един и същ при всяка поръчка. Иначе две поръчки с едни и същи два
    /// продукта могат да се заключат взаимно и базата да убие едната.
    /// </summary>
    private static IReadOnlyList<PoVariant> Saberi(IReadOnlyList<CartItemView> redove)
    {
        var grupi = redove.ToLookup(red => red.ProductVariantId);

        return [.. StockLedger.Podredi(redove.Select(red => red.ProductVariantId))
            .Select(variant => new PoVariant(
                variant,
                grupi[variant].Sum(red => red.Quantity),
                grupi[variant].First().ProductName))];
    }

    /// <summary>
    /// Кой ред не стига, ПРЕДИ плащането: карта не се таксува за нещо, което го
    /// няма. Само ранен отказ е; истинската проверка е в самото сваляне.
    /// </summary>
    private async Task<string?> NedostigAsync(
        IReadOnlyList<PoVariant> redove,
        CancellationToken cancellationToken)
    {
        var varianti = redove.Select(red => red.Variant).ToList();

        var fakti = await _context.ProductVariants
            .AsNoTracking()
            .Where(variant => varianti.Contains(variant.Id))
            .ToDictionaryAsync(variant => variant.Id, StockFacts.Of, cancellationToken);

        return redove.FirstOrDefault(red =>
            !fakti.TryGetValue(red.Variant, out var nalichnost)
            || !StockAvailability.Stiga(nalichnost, red.Kolichestvo)) is { } lipsva
                ? NeStiga(lipsva)
                : null;
    }

    private static string NeStiga(PoVariant red) =>
        $"„{red.Ime}“ вече не е наличен в това количество.";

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
            ShopSettingKeys.DdsRegistracia,
            ShopSettingKeys.ChasNaPriklyuchvane,
        ];

        var redove = await _context.SiteSettings
            .AsNoTracking()
            .Where(red => klyuchove.Contains(red.Key))
            .ToDictionaryAsync(red => red.Key, red => red.Value, cancellationToken);

        return new Nastroyki(
            DomainFreeShipping.OtNastroyka(redove.GetValueOrDefault(ShopSettingKeys.PragBezplatnaDostavka)),
            // Действащата ставка (Р321): без регистрация по ДДС новата поръчка е с
            // нула, а цената не се сменя. В същата заявка към настройките.
            VatBreakdown.Deystvashta(
                redove.GetValueOrDefault(ShopSettingKeys.DdsRegistracia),
                redove.GetValueOrDefault(ShopSettingKeys.StavkaDDS)),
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
