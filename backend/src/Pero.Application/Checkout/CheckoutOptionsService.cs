using Microsoft.EntityFrameworkCore;
using Pero.Application.Carts;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Common;
using Pero.Domain.Settings;
using Pero.Domain.Shipping;

using DomainFreeShipping = Pero.Domain.Carts.FreeShipping;

namespace Pero.Application.Checkout;

public class CheckoutOptionsService : ICheckoutOptionsService
{
    private readonly IPeroDbContext _context;
    private readonly ICartService _kolichki;
    private readonly IDateTime _clock;

    public CheckoutOptionsService(
        IPeroDbContext context,
        ICartService kolichki,
        IDateTime clock)
    {
        _context = context;
        _kolichki = kolichki;
        _clock = clock;
    }

    public async Task<Result<CheckoutOptions>> OptionsAsync(
        CartOwner owner,
        CancellationToken cancellationToken = default)
    {
        var kolichka = await _kolichki.GetAsync(owner, cancellationToken);

        if (!kolichka.Succeeded || kolichka.Value is null)
        {
            return Result<CheckoutOptions>.Failure(
                kolichka.Code ?? "cart.unavailable",
                kolichka.Error ?? "Количката не можа да се прочете.");
        }

        var suma = kolichka.Value.Subtotal;
        var nastroyki = await NastroykiAsync(cancellationToken);

        var metodi = await _context.ShippingMethods
            .AsNoTracking()
            .Where(metod => metod.IsActive)
            .OrderBy(metod => metod.SortOrder)
            .ThenBy(metod => metod.Name)
            .ToListAsync(cancellationToken);

        if (metodi.Count == 0)
        {
            return Result<CheckoutOptions>.Failure(
                "checkout.no_methods",
                "В момента няма активен метод на доставка. Свържи се с нас.");
        }

        // Гравирането добавя дни към срока — Етап 10 смята добавката, но нямаше
        // какво да я ползва. Тук тя най-после влиза в датата.
        var dopalnitelni = kolichka.Value.MaxEngravingExtraDays;

        var dostavka = metodi
            .Select(metod => Izgled(metod, suma, nastroyki, dopalnitelni, kolichka.Value))
            .ToList();

        var plashtaniya = await _context.PaymentMethods
            .AsNoTracking()
            .Where(metod => metod.IsActive)
            .OrderBy(metod => metod.SortOrder)
            .ThenBy(metod => metod.Name)
            .ToListAsync(cancellationToken);

        var kodoveNaDostavka = metodi.Select(metod => metod.Code).ToList();

        var plashtaneIzgled = plashtaniya
            .Select(metod =>
            {
                var nesavmestimi = kodoveNaDostavka
                    .Where(kod => !PaymentCompatibility.Varvi(metod.Code, kod))
                    .ToList();

                return new PaymentOption(
                    metod.Id,
                    metod.Code,
                    metod.Name,
                    metod.Description,
                    metod.Surcharge,
                    nesavmestimi,
                    nesavmestimi.Count == 0
                        ? null
                        : PaymentCompatibility.Prichina(metod.Code, nesavmestimi[0]));
            })
            .ToList();

        var dds = VatBreakdown.Ot(suma, nastroyki.StavkaDDS);

        return Result<CheckoutOptions>.Success(new CheckoutOptions(
            Subtotal: suma,
            SubtotalLeva: Money.Leva(suma),
            AllFree: dostavka.Count > 0 && dostavka.All(metod => metod.Free),
            EngravingExtraDays: dopalnitelni,
            Shipping: dostavka,
            Payment: plashtaneIzgled,
            Vat: new VatView(dds.Stavka, dds.SBezDanak, dds.Danak, dds.SDanak)));
    }

    public async Task<Result<IReadOnlyList<OfficeView>>> OfficesAsync(
        OfficeQuery request,
        CancellationToken cancellationToken = default)
    {
        var grad = request.City?.Trim() ?? string.Empty;

        if (grad.Length < 2)
        {
            // Празно търсене би върнало всички офиси в страната — тоест
            // падащия списък, който Р116 нарочно отказва.
            return Result<IReadOnlyList<OfficeView>>.Success([]);
        }

        var zayavka = _context.CourierOffices
            .AsNoTracking()
            .Where(ofis => ofis.IsActive && ofis.City.Contains(grad));

        if (!string.IsNullOrWhiteSpace(request.Carrier))
        {
            var prevozvach = request.Carrier.Trim();
            zayavka = zayavka.Where(ofis => ofis.Carrier == prevozvach);
        }

        if (request.OnlyAutomats == true)
        {
            zayavka = zayavka.Where(ofis => ofis.IsAutomat);
        }

        // Офисите, които методът приема (Р240) — в заявката към базата, ПРЕДИ
        // `Take(10)`: отрязани след подбора, десетте най-близки биха могли да
        // са все автомати, а метод „до гише“ да не предложи нито един офис.
        // Правилото е същото, което поръчката после проверява.
        if (!string.IsNullOrWhiteSpace(request.Method))
        {
            var kod = request.Method.Trim().ToLowerInvariant();

            var metod = await _context.ShippingMethods
                .AsNoTracking()
                .Where(red => red.Code == kod)
                .Select(red => new { red.Code, red.Carrier })
                .FirstOrDefaultAsync(cancellationToken);

            if (metod is not null)
            {
                if (OfficeRules.IskaAvtomat(metod.Code) is { } avtomat)
                {
                    zayavka = zayavka.Where(ofis => ofis.IsAutomat == avtomat);
                }

                if (!string.IsNullOrWhiteSpace(metod.Carrier))
                {
                    // SQL Server сравнява без разлика в регистъра, както
                    // `OfficeRules.Podhozhda`; краищата се режат и от двете страни.
                    var prevozvach = metod.Carrier.Trim();
                    zayavka = zayavka.Where(ofis => ofis.Carrier.Trim() == prevozvach);
                }
            }
        }

        var redove = await zayavka
            .OrderBy(ofis => ofis.IsAutomat)
            .ThenBy(ofis => ofis.Carrier)
            .ThenBy(ofis => ofis.Name)
            .Take(10)
            .Select(ofis => new OfficeView(
                ofis.Id,
                ofis.Carrier,
                ofis.Name,
                ofis.City,
                ofis.Address,
                ofis.OpeningHours,
                ofis.IsAutomat))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<OfficeView>>.Success(redove);
    }

    // --- Помощници ---------------------------------------------------------

    private ShippingOption Izgled(
        ShippingMethod metod,
        decimal suma,
        Nastroyki nastroyki,
        int dopalnitelniDni,
        CartView kolichka)
    {
        // Надбавката на класа — същата като в поръчката и в купона (Р319): трите
        // места смятат през едно правило, иначе поръчката пада с `price_changed`.
        var cena = ShippingPrice.Smetni(
            metod.Price,
            metod.FreeOver,
            nastroyki.Prag,
            suma,
            kolichka.Surcharge);

        var prozorec = DeliveryDate.Prozorec(
            _clock.Now,
            metod.LeadTimeDaysMin + dopalnitelniDni,
            metod.LeadTimeDaysMax + dopalnitelniDni,
            nastroyki.ChasNaPriklyuchvane);

        // Общото е същото събиране като в `OrderTotals` без купон, а левовете —
        // от общото, не сбор от закръглени левове (Р246).
        var obshto = suma + cena.Cena;

        return new ShippingOption(
            metod.Id,
            metod.Code,
            metod.Name,
            metod.Description,
            metod.Carrier,
            cena.Cena,
            Money.Leva(cena.Cena),
            cena.PalnaCena,
            cena.Bezplatna,
            cena.BezplatnaZaradiPraga,
            prozorec.Ot,
            prozorec.Do,
            metod.RequiresOffice,
            obshto,
            Money.Leva(obshto),
            cena.Nadbavka,
            cena.Nadbavka > 0m ? kolichka.SurchargeName : null,
            VatBreakdown.Ot(obshto, nastroyki.StavkaDDS).Danak);
    }

    private readonly record struct Nastroyki(decimal Prag, decimal StavkaDDS, int ChasNaPriklyuchvane);

    /// <summary>
    /// Трите настройки с ЕДНА заявка. Три отделни четения на един и същ
    /// малък речник са три обиколки до базата за всяко отваряне на екрана.
    /// </summary>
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
}
