using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Carts;
using Pero.Domain.Settings;
using Pero.Domain.Shipping;
using Pero.IntegrationTests.Infrastructure;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// Методите на доставка и плащане през HTTP (Етап 11).
///
/// Предметът е онова, което единичните тестове не могат да проверят: че
/// сървърът чете НАСТРОЙКИТЕ, а не константи; че прагът, ставката и часът
/// стигат от базата до тялото на отговора; и че крайната точка е анонимна и
/// НЕ ражда количка — гледането на продукт не бива да оставя ред в базата.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CheckoutOptionsTests
{
    private readonly PeroApiFactory _fabrika;

    public CheckoutOptionsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Самата крайна точка ------------------------------------------------

    [Fact]
    public async Task Opciite_se_chetat_bez_vhod_i_bez_kolichka()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/checkout/options");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var opcii = (await otgovor.Content.ReadFromJsonAsync<OpciiTyalo>())!;

        Assert.NotEmpty(opcii.Shipping);
        Assert.NotEmpty(opcii.Payment);
        Assert.Equal(0m, opcii.Subtotal);
    }

    /// <summary>
    /// Продуктовата страница вика тази крайна точка за срока. Ако четенето
    /// раждаше количка, всеки робот, минал през каталога, щеше да остави ред
    /// в базата — и изоставените колички (Етап 19) ставаха нечетими от шум.
    /// </summary>
    [Fact]
    public async Task Chetene_na_opciite_ne_sazdava_kolichka_i_ne_slaga_biskvitka()
    {
        var predi = await BroyKolichkiAsync();

        var klient = await _fabrika.KlientSBiskvitkiAsync();
        using var otgovor = await klient.GetAsync("/api/checkout/options");

        otgovor.EnsureSuccessStatusCode();

        Assert.Equal(predi, await BroyKolichkiAsync());
        Assert.DoesNotContain(
            CartLimits.ImeNaBiskvitka,
            string.Join(' ', otgovor.Headers.TryGetValues("Set-Cookie", out var redove)
                ? redove
                : []));
    }

    [Fact]
    public async Task Vseki_metod_nosi_konkretna_data_a_ne_broy_dni()
    {
        var opcii = await OpciiAsync();

        Assert.All(opcii.Shipping, metod =>
        {
            // ISO дата, не „1–2 работни дни“ (Р108): точно това отличава
            // срока, който клиентът може да провери, от обещание на едро.
            Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", metod.DeliveryFrom);
            Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", metod.DeliveryTo);
            Assert.True(
                string.CompareOrdinal(metod.DeliveryFrom, metod.DeliveryTo) <= 0,
                $"Краят на прозореца на „{metod.Name}“ е преди началото му.");
        });
    }

    /// <summary>
    /// Датата никога не пада в събота или неделя. Куриерът не работи тогава, а
    /// дата, на която никой не доставя, е по-лоша от липсваща дата.
    /// </summary>
    [Fact]
    public async Task Datite_ne_padat_v_pochiven_den()
    {
        var opcii = await OpciiAsync();

        Assert.All(opcii.Shipping, metod =>
        {
            foreach (var surova in new[] { metod.DeliveryFrom, metod.DeliveryTo })
            {
                var den = DateOnly.Parse(surova).DayOfWeek;

                Assert.False(
                    den is DayOfWeek.Saturday or DayOfWeek.Sunday,
                    $"„{metod.Name}“ обещава доставка в {den} ({surova}).");
            }
        });
    }

    [Fact]
    public async Task Nalozheniyat_platezh_ne_varvi_s_bankov_prevod_po_kod()
    {
        var opcii = await OpciiAsync();

        var nalozhen = opcii.Payment.Single(metod => metod.Code == PaymentCodes.NalozhenPlatezh);
        var karta = opcii.Payment.Single(metod => metod.Code == PaymentCodes.Karta);

        // Р117: наложеният платеж върви с всичко, картата — също. Несъвместим
        // е само автоматът с наложен платеж, ако такъв метод е активен.
        Assert.Empty(karta.IncompatibleWith);
        Assert.DoesNotContain(ShippingCodes.DoOfis, nalozhen.IncompatibleWith);
    }

    /// <summary>
    /// Несъвместимостта СЕ ПРИДРУЖАВА от причина. „Не е наличен“ без обяснение
    /// кара клиента да смени метода на доставка напосоки.
    /// </summary>
    [Fact]
    public async Task Nesavmestimiyat_nachin_nosi_prichina()
    {
        var opcii = await OpciiAsync();

        Assert.All(
            opcii.Payment.Where(metod => metod.IncompatibleWith.Count > 0),
            metod => Assert.False(string.IsNullOrWhiteSpace(metod.Reason)));
    }

    // --- Настройките наистина стигат дотук ----------------------------------

    /// <summary>
    /// Прагът от „Настройки · Магазин“ прави доставката безплатна. Проверката
    /// е срещу най-честия начин да се счупи такова нещо: число, зашито в кода,
    /// което случайно съвпада с настройката.
    /// </summary>
    [Fact]
    public async Task Pragat_ot_nastroykite_pravi_dostavkata_bezplatna()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);

        var predishen = await NastroykaAsync(ShopSettingKeys.PragBezplatnaDostavka);

        try
        {
            // Праг, който една бройка НЕ стига да покрие.
            await ZadaiNastroykaAsync(ShopSettingKeys.PragBezplatnaDostavka, "100000");

            var klient = await _fabrika.KlientSBiskvitkiAsync();
            await DobaviAsync(klient, variant, 1);

            var skap = await OpciiAsync(klient);

            Assert.False(skap.AllFree);
            Assert.Contains(skap.Shipping, metod => !metod.Free);

            // Праг нула: всеки метод без свой собствен праг става безплатен.
            await ZadaiNastroykaAsync(ShopSettingKeys.PragBezplatnaDostavka, "0.01");

            var evtin = await OpciiAsync(klient);

            Assert.True(evtin.AllFree);
            Assert.All(evtin.Shipping, metod =>
            {
                Assert.True(metod.Free);
                Assert.True(metod.FreeBecauseOfThreshold);

                // Пълната цена ОСТАВА в тялото: макетът иска зачертано число
                // до „Безплатна“, за да се види спестеното.
                Assert.True(metod.FullPrice > 0m);
            });
        }
        finally
        {
            await ZadaiNastroykaAsync(ShopSettingKeys.PragBezplatnaDostavka, predishen);
        }
    }

    [Fact]
    public async Task Stavkata_na_dds_ot_nastroykite_razbiva_sumata()
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);

        var predishna = await NastroykaAsync(ShopSettingKeys.StavkaDDS);

        try
        {
            await ZadaiNastroykaAsync(ShopSettingKeys.StavkaDDS, "0.09");

            var klient = await _fabrika.KlientSBiskvitkiAsync();
            var kolichka = await DobaviAsync(klient, variant, 1);

            var opcii = await OpciiAsync(klient);

            Assert.Equal(0.09m, opcii.Vat.Rate);

            // Цените в каталога са С включен данък, затова разбивката се смята
            // ОБРАТНО: брутото е сумата, а не сумата плюс данък.
            Assert.Equal(kolichka.Subtotal, opcii.Vat.Gross);
            Assert.Equal(opcii.Vat.Gross, opcii.Vat.Net + opcii.Vat.Tax);
            Assert.True(opcii.Vat.Net < opcii.Vat.Gross);
        }
        finally
        {
            await ZadaiNastroykaAsync(ShopSettingKeys.StavkaDDS, predishna);
        }
    }

    /// <summary>
    /// Гравирането добавя дни към срока. Етап 10 смяташе добавката, но нямаше
    /// какво да я ползва — тук тя влиза в датата.
    /// </summary>
    [Fact]
    public async Task Graviraneto_otmestva_datata_napred()
    {
        // Писалката е продуктът с гравиране в сцената: `EngravingExtraDays = 2`.
        var scena = await ProduktScenata.Vzemi(_fabrika);
        var variant = await VariantAsync(scena.SkuCherenEF);

        var bez = await _fabrika.KlientSBiskvitkiAsync();
        await DobaviAsync(bez, variant, 1);
        var opciiBez = await OpciiAsync(bez);

        var sGravirane = await _fabrika.KlientSBiskvitkiAsync();
        var kolichka = await DobaviAsync(sGravirane, variant, 1, "Перо");

        Assert.True(
            kolichka.MaxEngravingExtraDays > 0,
            "Сценарият очаква продукт, чието гравиране добавя дни.");

        var opciiS = await OpciiAsync(sGravirane);

        Assert.Equal(kolichka.MaxEngravingExtraDays, opciiS.EngravingExtraDays);
        Assert.All(opciiS.Shipping, metod =>
        {
            var bezNego = opciiBez.Shipping.Single(red => red.Code == metod.Code);

            Assert.True(
                string.CompareOrdinal(metod.DeliveryFrom, bezNego.DeliveryFrom) > 0,
                $"Гравирането не отмести „{metod.Name}“.");
        });
    }

    // --- Офисите (Р116) -----------------------------------------------------

    [Fact]
    public async Task Prazno_tarsene_na_ofis_vrashta_prazen_spisak()
    {
        var klient = await _fabrika.KlientAsync();

        // Празното търсене би върнало всички офиси в страната — тоест падащия
        // списък, който Р116 нарочно отказва.
        using var otgovor = await klient.GetAsync("/api/checkout/offices?city=");

        otgovor.EnsureSuccessStatusCode();

        var ofisi = (await otgovor.Content.ReadFromJsonAsync<OfisTyalo[]>())!;

        Assert.Empty(ofisi);
    }

    [Fact]
    public async Task Ofisite_se_tarsyat_po_chast_ot_imeto_na_grada()
    {
        var grad = await SobstvenOfisAsync();

        var klient = await _fabrika.KlientAsync();

        // Търсене по ЧАСТ от името: човек, който пише „Пловд“, трябва да
        // намери Пловдив, без да познае края на думата.
        using var otgovor = await klient.GetAsync($"/api/checkout/offices?city={grad[..^1]}");

        otgovor.EnsureSuccessStatusCode();

        var ofisi = (await otgovor.Content.ReadFromJsonAsync<OfisTyalo[]>())!;

        Assert.NotEmpty(ofisi);
        Assert.All(ofisi, ofis => Assert.Contains(grad[..^1], ofis.City, StringComparison.Ordinal));

        // Работното време е ИСТИНСКАТА причина за избора на офис и затова го
        // има във всеки ред, а не зад още едно щракане.
        Assert.All(ofisi, ofis => Assert.False(string.IsNullOrWhiteSpace(ofis.OpeningHours)));
    }

    [Fact]
    public async Task Avtomatite_se_filtrirat_otdelno()
    {
        var grad = await SobstvenOfisAsync();

        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync(
            $"/api/checkout/offices?city={grad}&automats=true");

        otgovor.EnsureSuccessStatusCode();

        var ofisi = (await otgovor.Content.ReadFromJsonAsync<OfisTyalo[]>())!;

        Assert.NotEmpty(ofisi);
        Assert.All(ofisi, ofis => Assert.True(ofis.IsAutomat));

        // Двата реда в града са един офис и един автомат: филтърът трябва да
        // е изхвърлил точно единия.
        Assert.Single(ofisi);
    }

    [Fact]
    public async Task Izklyuchen_ofis_ne_izliza_v_tarseneto()
    {
        var grad = await SobstvenOfisAsync(aktivni: false);

        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync($"/api/checkout/offices?city={grad}");

        otgovor.EnsureSuccessStatusCode();

        var ofisi = (await otgovor.Content.ReadFromJsonAsync<OfisTyalo[]>())!;

        Assert.Empty(ofisi);
    }

    // --- Помощници ----------------------------------------------------------

    private async Task<OpciiTyalo> OpciiAsync(HttpClient? klient = null)
    {
        klient ??= await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/checkout/options");

        otgovor.EnsureSuccessStatusCode();

        return (await otgovor.Content.ReadFromJsonAsync<OpciiTyalo>())!;
    }

    private static async Task<KolichkaKratko> DobaviAsync(
        HttpClient klient,
        Guid variant,
        int kolichestvo,
        string? gravirane = null)
    {
        using var otgovor = await klient.PostAsJsonAsync(
            "/api/cart/items",
            new { productVariantId = variant, quantity = kolichestvo, engravingText = gravirane });

        otgovor.EnsureSuccessStatusCode();

        return (await otgovor.Content.ReadFromJsonAsync<KolichkaKratko>())!;
    }

    private Task<Guid> VariantAsync(string sku) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .ProductVariants
                .Where(variant => variant.Sku == sku)
                .Select(variant => variant.Id)
                .FirstAsync());

    private Task<int> BroyKolichkiAsync() =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>().Carts.CountAsync());

    private Task<string> NastroykaAsync(string klyuch) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var red = await baza.SiteSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(nastroyka => nastroyka.Key == klyuch);

            return red?.Value ?? string.Empty;
        });

    private Task ZadaiNastroykaAsync(string klyuch, string stoynost) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var red = await baza.SiteSettings.FirstOrDefaultAsync(
                nastroyka => nastroyka.Key == klyuch);

            if (red is null)
            {
                baza.SiteSettings.Add(new Domain.Settings.SiteSetting
                {
                    Key = klyuch,
                    Value = stoynost,
                });
            }
            else
            {
                red.Value = stoynost;
            }

            await baza.SaveChangesAsync();
        });

    /// <summary>
    /// Свой град със свои два офиса (един гишов, един автомат), вместо демо
    /// данните: те влизат само в Development и присъствието им зависи от
    /// средата, а тест, който пада заради среда, не казва нищо за кода.
    ///
    /// Градът е уникален за всяко извикване — така броячите на този тест не
    /// зависят от онова, което друг тест е оставил в базата.
    /// </summary>
    private async Task<string> SobstvenOfisAsync(bool aktivni = true)
    {
        // `Guid.NewGuid`, НЕ `CreateVersion7`: при версия 7 първите знаци са
        // горните битове на времевия печат и не се менят с дни — отрязани до
        // дванайсет знака, два града биха излезли еднакви и филтърът по
        // автомати щеше да брои чуждите редове.
        var grad = $"Градище{Guid.NewGuid():N}"[..12];

        await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            baza.CourierOffices.AddRange(
                new CourierOffice
                {
                    Carrier = "Проба",
                    ExternalId = $"t-{Guid.NewGuid():N}"[..16],
                    Name = "Гише „Проба“",
                    City = grad,
                    Address = "ул. Пробна 1",
                    OpeningHours = "09:00–18:00",
                    IsAutomat = false,
                    IsActive = aktivni,
                },
                new CourierOffice
                {
                    Carrier = "Проба",
                    ExternalId = $"t-{Guid.NewGuid():N}"[..16],
                    Name = "Автомат „Проба“",
                    City = grad,
                    Address = "бул. Пробен 2",
                    OpeningHours = "24/7",
                    IsAutomat = true,
                    IsActive = aktivni,
                });

            await baza.SaveChangesAsync();
        });

        return grad;
    }

    private sealed record OpciiTyalo(
        decimal Subtotal,
        decimal SubtotalLeva,
        bool AllFree,
        int EngravingExtraDays,
        MetodTyalo[] Shipping,
        PlashtaneTyalo[] Payment,
        DdsTyalo Vat);

    private sealed record MetodTyalo(
        Guid Id,
        string Code,
        string Name,
        string? Description,
        string? Carrier,
        decimal Price,
        decimal PriceLeva,
        decimal FullPrice,
        bool Free,
        bool FreeBecauseOfThreshold,
        string DeliveryFrom,
        string DeliveryTo,
        bool RequiresOffice);

    private sealed record PlashtaneTyalo(
        Guid Id,
        string Code,
        string Name,
        string? Description,
        decimal Surcharge,
        IReadOnlyList<string> IncompatibleWith,
        string? Reason);

    private sealed record DdsTyalo(decimal Rate, decimal Net, decimal Tax, decimal Gross);

    private sealed record OfisTyalo(
        Guid Id,
        string Carrier,
        string Name,
        string City,
        string Address,
        string OpeningHours,
        bool IsAutomat);

    private sealed record KolichkaKratko(
        int ItemCount,
        decimal Subtotal,
        int MaxEngravingExtraDays);
}
