using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Catalog;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Цената и периодът на промоцията от страницата на продукта (Р201–Р203).
///
/// Датите са от 2031 г., за да е моментът точно число, а не сметка спрямо днес:
/// зимното време на България е два часа пред UTC.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductPricingTests
{
    private static readonly DateTimeOffset KrayNa31Dekemvri =
        new(2031, 12, 31, 21, 59, 59, TimeSpan.Zero);

    private readonly PeroApiFactory _fabrika;

    public ProductPricingTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Samo_Do_zapochva_ot_zapisa_i_ne_pipa_nishto_drugo()
    {
        var (klient, produkt) = await ProduktAsync("ce1");
        var variant = await _fabrika.VariantNaAsync(produkt.Id);

        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.Id == variant)
            .ExecuteUpdateAsync(red => red
                .SetProperty(x => x.Stock, 7)
                .SetProperty(x => x.LowStockThreshold, 4)
                .SetProperty(x => x.PackSize, 6)
                .SetProperty(x => x.ProductImageId, Guid.CreateVersion7())
                .SetProperty(x => x.SortOrder, 3)));

        var predi = await VariantAsync(variant);
        var ot = DateTimeOffset.UtcNow;
        var sled = await ZapishiAsync(klient, produkt, Cena(65.45m, 58.90m, null, "2031-12-31"));
        var do_ = DateTimeOffset.UtcNow;

        var cena = sled.Pricing!;

        Assert.Equal((65.45m, 58.90m), (cena.Price, cena.SalePrice));
        Assert.InRange(cena.SaleStartsAt!.Value, ot, do_);
        Assert.Equal(KrayNa31Dekemvri, cena.SaleEndsAt);
        Assert.Equal(new DateOnly(2031, 12, 31), cena.SaleTo);
        Assert.InRange(sled.ServerNow, cena.SaleStartsAt.Value, do_);

        // Каквото е видял отговорът, е и в базата, а другото е същото.
        var zapisan = await VariantAsync(variant);

        Assert.Equal(
            (cena.Price, cena.SalePrice, cena.SaleStartsAt, cena.SaleEndsAt),
            (zapisan.Price, zapisan.SalePrice, zapisan.SaleStartsAt, zapisan.SaleEndsAt));
        Assert.Equal(Drugoto(predi), Drugoto(zapisan));
        Assert.Equal(7, zapisan.Stock);

        var istoriya = await IstoriyaAsync(klient, variant);

        Assert.Equal(2, istoriya.Length);
        Assert.Equal(
            (cena.Price, cena.SalePrice, cena.SaleStartsAt, cena.SaleEndsAt),
            (istoriya[0].Price, istoriya[0].SalePrice, istoriya[0].SaleStartsAt, istoriya[0].SaleEndsAt));
        Assert.Equal(cena.SaleStartsAt, istoriya[0].ChangedAt);
        Assert.NotNull(istoriya[0].ChangedByUserId);
    }

    [Fact]
    public async Task Chetirite_sachetaniya_ot_dati_stavat_momenti()
    {
        var (klient, produkt) = await ProduktAsync("ce2");

        var dvete = (await ZapishiAsync(
            klient, produkt, Cena(65.45m, 58.90m, "2031-01-10", "2031-07-20"))).Pricing!;

        Assert.Equal(new DateTimeOffset(2031, 1, 9, 22, 0, 0, TimeSpan.Zero), dvete.SaleStartsAt);
        Assert.Equal(new DateTimeOffset(2031, 7, 20, 20, 59, 59, TimeSpan.Zero), dvete.SaleEndsAt);
        Assert.Equal(
            (new DateOnly(2031, 1, 10), new DateOnly(2031, 7, 20)), (dvete.SaleFrom, dvete.SaleTo));

        var samoOt = (await ZapishiAsync(
            klient, produkt, Cena(65.45m, 58.90m, "2031-01-10", null))).Pricing!;

        Assert.Equal(dvete.SaleStartsAt, samoOt.SaleStartsAt);
        Assert.Null(samoOt.SaleEndsAt);
        Assert.Null(samoOt.SaleTo);

        var bezDati = (await ZapishiAsync(klient, produkt, Cena(65.45m, 58.90m))).Pricing!;

        Assert.Equal(58.90m, bezDati.SalePrice);
        Assert.Null(bezDati.SaleStartsAt);
        Assert.Null(bezDati.SaleEndsAt);

        var bezPromociya = (await ZapishiAsync(klient, produkt, Cena(65.45m))).Pricing!;

        Assert.Equal(65.45m, bezPromociya.Price);
        Assert.Null(bezPromociya.SalePrice);
        Assert.Null(bezPromociya.SaleStartsAt);
        Assert.Null(bezPromociya.SaleEndsAt);
    }

    /// <summary>
    /// Страница, отворена от сутринта, не бива да върне старата цена, нито да
    /// прескочи продажба.
    /// </summary>
    [Fact]
    public async Task Bez_pricing_cenata_i_nalichnostta_ostavat_kakvito_sa_v_bazata()
    {
        var (klient, produkt) = await ProduktAsync("ce3");
        var variant = await _fabrika.VariantNaAsync(produkt.Id);

        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.Id == variant)
            .ExecuteUpdateAsync(red => red
                .SetProperty(x => x.Stock, 1)
                .SetProperty(x => x.Price, 80m)
                .SetProperty(x => x.SalePrice, 70m)));

        var sled = await ZapishiAsync(klient, produkt, null, "Сменено име ce3");

        Assert.Equal("Сменено име ce3", sled.Name);
        Assert.Equal((80m, 70m), (sled.Pricing!.Price, sled.Pricing.SalePrice));
        Assert.Equal(1, (await VariantAsync(variant)).Stock);
        Assert.Single(await IstoriyaAsync(klient, variant));
    }

    [Fact]
    public async Task Red_v_istoriyata_ima_samo_pri_promyana_i_datite_sa_promyana()
    {
        var (klient, produkt) = await ProduktAsync("ce4");
        var variant = await _fabrika.VariantNaAsync(produkt.Id);

        var parvi = await ZapishiAsync(klient, produkt, Cena(65.45m, 58.90m, null, "2031-12-31"));

        // Така го връща панелът: „От“ вече показва деня на записа.
        var dnes = parvi.Pricing!.SaleFrom!.Value.ToString("O");
        var vtori = await ZapishiAsync(klient, produkt, Cena(65.45m, 58.90m, dnes, "2031-12-31"));

        Assert.Equal(parvi.Pricing, vtori.Pricing);
        Assert.Equal(2, (await IstoriyaAsync(klient, variant)).Length);

        var udalzhen = await ZapishiAsync(klient, produkt, Cena(65.45m, 58.90m, dnes, "2032-01-05"));
        var istoriya = await IstoriyaAsync(klient, variant);

        Assert.Equal(3, istoriya.Length);
        Assert.Equal(parvi.Pricing.SaleStartsAt, udalzhen.Pricing!.SaleStartsAt);
        Assert.Equal(udalzhen.Pricing.SaleEndsAt, istoriya[0].SaleEndsAt);
        Assert.Equal((65.45m, 58.90m), (istoriya[0].Price, istoriya[0].SalePrice));
    }

    /// <summary>
    /// Панелът има само „Обикновен продукт“ (Р204): една цена за целия продукт. И
    /// изключеният вариант я получава, иначе включен отново би върнал старата.
    /// </summary>
    [Fact]
    public async Task Vsichki_varianti_poluchavat_ednata_cena_a_drugoto_im_ostava()
    {
        var (klient, produkt) = await ProduktAsync("ce5");

        await DobaviVariantiAsync(
            Variant(produkt.Id, "vtori", 90m, nalichnost: 5),
            Variant(produkt.Id, "treti", 110m, nalichnost: 0, aktiven: false));

        var predi = await VariantiteAsync(produkt.Id);
        var procheteno = await klient.ProchetiProduktaAsync(produkt.Id);

        Assert.Equal(ProduktPomoshtnitsi.Cena, procheteno.Pricing!.Price);
        Assert.True(procheteno.Pricing.PriceVaries);

        var sled = await ZapishiAsync(klient, produkt, Cena(65.45m, 58.90m, null, "2031-12-31"));

        Assert.False(sled.Pricing!.PriceVaries);

        var zapisani = await VariantiteAsync(produkt.Id);

        Assert.Equal(3, zapisani.Length);
        Assert.All(zapisani, variant => Assert.Equal(
            (65.45m, 58.90m, sled.Pricing.SaleStartsAt, KrayNa31Dekemvri),
            (variant.Price, variant.SalePrice, variant.SaleStartsAt, variant.SaleEndsAt)));
        Assert.Equal(predi.Select(Drugoto), zapisani.Select(Drugoto));

        foreach (var variant in zapisani)
        {
            Assert.Equal(KrayNa31Dekemvri, (await IstoriyaAsync(klient, variant.Id))[0].SaleEndsAt);
        }

        // Същото втори път не пише нищо.
        var redove = await RedoveVIstoriyataAsync(produkt.Id);
        var dnes = sled.Pricing.SaleFrom!.Value.ToString("O");

        await ZapishiAsync(klient, produkt, Cena(65.45m, 58.90m, dnes, "2031-12-31"));

        Assert.Equal(redove, await RedoveVIstoriyataAsync(produkt.Id));
    }

    [Fact]
    public async Task Bez_pricing_variantite_pazyat_razlichnite_si_ceni()
    {
        var (klient, produkt) = await ProduktAsync("ce6");

        await DobaviVariantiAsync(Variant(produkt.Id, "vtori", 90m, nalichnost: 5));

        await ZapishiAsync(klient, produkt, null, "Сменено име ce6");

        Assert.Equal(
            [ProduktPomoshtnitsi.Cena, 90m],
            (await VariantiteAsync(produkt.Id)).Select(variant => variant.Price));
    }

    /// <summary>Панелът показва цената, която клиентът вижда, щом отвори продукта.</summary>
    [Fact]
    public async Task Pokazva_se_cenata_koyato_magazinat_pokazva_parva()
    {
        var (klient, produkt) = await ProduktAsync("ce13");
        var parvi = await _fabrika.VariantNaAsync(produkt.Id);

        await DobaviVariantiAsync(Variant(produkt.Id, "vtori", 90m, nalichnost: 5));
        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.Id == parvi)
            .ExecuteUpdateAsync(red => red.SetProperty(x => x.Stock, 0)));

        var vPanela = (await klient.ProchetiProduktaAsync(produkt.Id)).Pricing!;
        var vMagazina = (await klient.GetFromJsonAsync<VitrinaProduktTyalo>(
            $"/api/catalog/product/{produkt.Slug}"))!;

        Assert.Equal(90m, vPanela.Price);
        Assert.Equal(vMagazina.Variant!.Price, vPanela.Price);
    }

    [Fact]
    public async Task Edin_variant_s_os_e_edin_variant()
    {
        var (klient, produkt) = await ProduktAsync("ce7");
        var variant = await _fabrika.VariantNaAsync(produkt.Id);

        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.Id == variant)
            .ExecuteUpdateAsync(red => red.SetProperty(x => x.AxisKey, "os=stoynost")));

        var sled = await ZapishiAsync(klient, produkt, Cena(65.45m, 58.90m));

        Assert.Equal((65.45m, 58.90m), (sled.Pricing!.Price, sled.Pricing.SalePrice));
        Assert.Equal("os=stoynost", (await VariantAsync(variant)).AxisKey);
    }

    public static TheoryData<string, object, string, string> Otkazi => new()
    {
        { "празна редовна", Cena(null), "Price", RedovnaTekst },
        { "нула редовна", Cena(0m), "Price", RedovnaTekst },
        { "отрицателна редовна", Cena(-5m), "Price", RedovnaTekst },
        { "нула промоционална", Cena(65.45m, 0m), "SalePrice", PromoTekst },
        { "отрицателна промоционална", Cena(65.45m, -1m), "SalePrice", PromoTekst },
        { "равна на редовната", Cena(65.45m, 65.45m), "SalePrice", PodRedovnataTekst },
        { "над редовната", Cena(65.45m, 70m), "SalePrice", PodRedovnataTekst },
        { "три цифри в редовната", Cena(65.455m), "Price", CifriTekst },
        { "три цифри в промоционалната", Cena(65.45m, 58.905m), "SalePrice", CifriTekst },
        { "„До“ без цена", Cena(65.45m, null, null, "2031-12-31"), "SalePrice", DatiBezCenaTekst },
        { "„От“ без цена", Cena(65.45m, null, "2031-12-31"), "SalePrice", DatiBezCenaTekst },
        { "край преди начало", Cena(65.45m, 58.90m, "2031-01-20", "2031-01-10"), "SaleTo", "Краят е преди началото." },
        { "„От“ в 27 г.", Cena(65.45m, 58.90m, "0027-01-20", "2031-01-10"), "SaleFrom", GodinaTekst },
        { "„От“ в 2101 г.", Cena(65.45m, 58.90m, "2101-01-01"), "SaleFrom", GodinaTekst },
        { "„До“ в 27 г.", Cena(65.45m, 58.90m, "2031-01-20", "0027-01-10"), "SaleTo", GodinaTekst },
        { "„До“ в 2101 г.", Cena(65.45m, 58.90m, null, "2101-01-01"), "SaleTo", GodinaTekst },
    };

    private const string RedovnaTekst = "Въведи редовна цена, по-голяма от нула.";
    private const string PromoTekst = "Промоционалната цена трябва да е по-голяма от нула.";
    private const string PodRedovnataTekst = "Промоционалната цена трябва да е по-ниска от редовната.";
    private const string CifriTekst = "Цената е с най-много две цифри след запетаята.";
    private const string DatiBezCenaTekst = "Въведи промоционална цена или изчисти датите.";
    private const string GodinaTekst = "Провери годината.";

    [Theory]
    [MemberData(nameof(Otkazi), DisableDiscoveryEnumeration = true)]
    public async Task Otkazat_sochi_poleto(string kakvo, object pricing, string pole, string tekst)
    {
        var (klient, produkt) = await ProduktAsync($"ce8-{Guid.CreateVersion7():N}");

        using var otkaz = await klient.PutAsJsonAsync(
            $"/api/products/{produkt.Id}", Tyalo(produkt, pricing, "Не бива да остане"));

        Assert.True(otkaz.StatusCode == HttpStatusCode.BadRequest, kakvo);

        var greshka = Assert.Single((await otkaz.ProblemAsync())!.Errors!);

        Assert.Equal(pole, greshka.Key);
        Assert.Equal([tekst], greshka.Value);

        var sled = await klient.ProchetiProduktaAsync(produkt.Id);

        Assert.Equal((produkt.Name, produkt.Pricing), (sled.Name, sled.Pricing));
    }

    [Fact]
    public async Task Sashtiyat_den_za_nachalo_i_kray_e_pozvolen()
    {
        var (klient, produkt) = await ProduktAsync("ce9");
        var cena = (await ZapishiAsync(
            klient, produkt, Cena(65.45m, 58.90m, "2031-07-20", "2031-07-20"))).Pricing!;

        Assert.Equal(new DateTimeOffset(2031, 7, 19, 21, 0, 0, TimeSpan.Zero), cena.SaleStartsAt);
        Assert.Equal(new DateTimeOffset(2031, 7, 20, 20, 59, 59, TimeSpan.Zero), cena.SaleEndsAt);
    }

    /// <summary>
    /// Редовната цена на продукт с изтекла промоция трябва да може да се сменя,
    /// без човекът първо да чисти старите дати.
    /// </summary>
    [Fact]
    public async Task Iztekla_promociya_spira_samo_promenite_po_neya()
    {
        var (klient, produkt) = await ProduktAsync("ce10");
        var variant = await _fabrika.VariantNaAsync(produkt.Id);
        var nachalo = new DateTimeOffset(2026, 1, 9, 22, 0, 0, TimeSpan.Zero);
        var kray = new DateTimeOffset(2026, 1, 20, 21, 59, 59, TimeSpan.Zero);

        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.Id == variant)
            .ExecuteUpdateAsync(red => red
                .SetProperty(x => x.Price, 65.45m)
                .SetProperty(x => x.SalePrice, 58.90m)
                .SetProperty(x => x.SaleStartsAt, nachalo)
                .SetProperty(x => x.SaleEndsAt, kray)));

        var sled = await ZapishiAsync(
            klient, produkt, Cena(70m, 58.90m, "2026-01-10", "2026-01-20"));

        Assert.Equal((70m, nachalo, kray),
            (sled.Pricing!.Price, sled.Pricing.SaleStartsAt, sled.Pricing.SaleEndsAt));

        foreach (var pricing in new[]
        {
            Cena(70m, 60m, "2026-01-10", "2026-01-20"),
            Cena(70m, 58.90m, null, "2026-01-20"),
            Cena(70m, 58.90m, "2026-01-11", "2026-01-20"),
            Cena(70m, 58.90m, "2026-01-10", "2026-01-21"),
        })
        {
            using var otkaz = await klient.PutAsJsonAsync(
                $"/api/products/{produkt.Id}",
                Tyalo(sled, pricing, "Не бива да остане", "ce10-nov-adres"));

            Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);

            var problem = (await otkaz.ProblemAsync())!;

            Assert.Equal("product.sale_end_passed", problem.Code);
            Assert.Equal(
                "Крайната дата вече е минала. Смени я или изчисти двете дати.", problem.Title);
        }

        var nakraya = await klient.ProchetiProduktaAsync(produkt.Id);

        Assert.Equal((sled.Name, sled.Slug, sled.Pricing), (nakraya.Name, nakraya.Slug, nakraya.Pricing));

        // Изчистването на датите пуска промоцията веднага, без срок.
        var pusnata = await ZapishiAsync(klient, sled, Cena(70m, 60m));

        Assert.Equal(60m, pusnata.Pricing!.SalePrice);
        Assert.Null(pusnata.Pricing.SaleStartsAt);
        Assert.Null(pusnata.Pricing.SaleEndsAt);
    }

    /// <summary>Крайният ден е включително: днешна дата още не е минала.</summary>
    [Fact]
    public async Task Kray_dnes_se_priema_a_vchera_ne()
    {
        var (klient, produkt) = await ProduktAsync("ce11");
        var dnes = Pero.Domain.Common.ShopTime.DateOf(DateTimeOffset.UtcNow);

        using var otkaz = await klient.PutAsJsonAsync(
            $"/api/products/{produkt.Id}",
            Tyalo(produkt, Cena(65.45m, 58.90m, null, dnes.AddDays(-1).ToString("O"))));

        Assert.Equal("product.sale_end_passed", (await otkaz.ProblemAsync())!.Code);

        var sled = await ZapishiAsync(
            klient, produkt, Cena(65.45m, 58.90m, null, dnes.ToString("O")));

        Assert.Equal(dnes, sled.Pricing!.SaleTo);
    }

    [Fact]
    public async Task Ekranat_s_variantite_i_dubliraneto_pazyat_perioda()
    {
        var (klient, produkt) = await ProduktAsync("ce12");
        var variant = await _fabrika.VariantNaAsync(produkt.Id);
        var nachalo = new DateTimeOffset(2031, 1, 9, 22, 0, 0, TimeSpan.Zero);

        async Task<IstoriyaTyalo[]> PrezVarianta(DateTimeOffset kray, int nalichnost)
        {
            await klient.ZapishiAsync<VariantTyalo>($"/api/variants/{variant}", new
            {
                price = 65.45m,
                salePrice = 58.90m,
                saleStartsAt = nachalo,
                saleEndsAt = kray,
                stock = nalichnost,
                isActive = true,
            });

            return await IstoriyaAsync(klient, variant);
        }

        var parvi = await PrezVarianta(KrayNa31Dekemvri, 3);

        Assert.Equal(2, parvi.Length);
        Assert.Equal((nachalo, KrayNa31Dekemvri), (parvi[0].SaleStartsAt, parvi[0].SaleEndsAt));

        // Само датата е друга: нов ред. Само наличността: без нов ред.
        var vtori = await PrezVarianta(KrayNa31Dekemvri.AddDays(5), 3);

        Assert.Equal(3, vtori.Length);
        Assert.Equal(KrayNa31Dekemvri.AddDays(5), vtori[0].SaleEndsAt);
        Assert.Equal(3, (await PrezVarianta(KrayNa31Dekemvri.AddDays(5), 9)).Length);

        var kopie = await klient.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(
                new ProduktOsnova(produkt.CategoryId, produkt.BrandId),
                "Копие ce12", "ce12-kopie", cena: 70m, kopieOt: produkt.Id));

        var red = Assert.Single(
            await IstoriyaAsync(klient, await _fabrika.VariantNaAsync(kopie.Id)));

        Assert.Equal(
            (70m, 58.90m, nachalo, KrayNa31Dekemvri.AddDays(5)),
            (red.Price, red.SalePrice, red.SaleStartsAt, red.SaleEndsAt));
        Assert.Equal(kopie.Pricing!.SaleEndsAt, red.SaleEndsAt);
    }

    // --- Помощници ----------------------------------------------------------

    private async Task<(HttpClient Klient, ProduktDetailTyalo Produkt)> ProduktAsync(string prefiks)
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var osnova = await klient.OsnovaAsync(prefiks);

        return (klient, await klient.ProduktAsync(
            osnova, $"Продукт {prefiks}", $"{prefiks}-produkt", $"{prefiks}-SKU"));
    }

    private static object Cena(
        decimal? cena, decimal? promo = null, string? ot = null, string? do_ = null) =>
        new { price = cena, salePrice = promo, saleFrom = ot, saleTo = do_ };

    private static object Tyalo(
        ProduktDetailTyalo produkt, object? pricing, string? ime = null, string? slug = null) => new
        {
            name = ime ?? produkt.Name,
            slug = slug ?? produkt.Slug,
            kind = produkt.Kind,
            categoryId = produkt.CategoryId,
            brandId = produkt.BrandId,
            shortDescription = produkt.ShortDescription,
            description = produkt.Description,
            manufacturerName = produkt.ManufacturerName,
            manufacturerAddress = produkt.ManufacturerAddress,
            pricing,
        };

    private static Task<ProduktDetailTyalo> ZapishiAsync(
        HttpClient klient, ProduktDetailTyalo produkt, object? pricing, string? ime = null) =>
        klient.ZapishiAsync<ProduktDetailTyalo>(
            $"/api/products/{produkt.Id}", Tyalo(produkt, pricing, ime));

    private static async Task<IstoriyaTyalo[]> IstoriyaAsync(HttpClient klient, Guid variant) =>
        (await klient.GetFromJsonAsync<IstoriyaTyalo[]>($"/api/variants/{variant}/price-history"))!;

    private Task<ProductVariant> VariantAsync(Guid id) =>
        _fabrika.VBazataAsync(baza => baza.ProductVariants.AsNoTracking().SingleAsync(red => red.Id == id));

    /// <summary>Всичко във варианта, което не е цена.</summary>
    private static object Drugoto(ProductVariant variant) => (
        variant.Sku,
        variant.AxisKey,
        variant.Stock,
        variant.LowStockThreshold,
        variant.ProductImageId,
        variant.PackSize,
        variant.IsActive,
        variant.SortOrder);

    private Task<ProductVariant[]> VariantiteAsync(Guid produkt) =>
        _fabrika.VBazataAsync(baza => baza.ProductVariants
            .AsNoTracking()
            .Where(red => red.ProductId == produkt)
            .OrderBy(red => red.SortOrder)
            .ToArrayAsync());

    private Task<int> RedoveVIstoriyataAsync(Guid produkt) =>
        _fabrika.VBazataAsync(baza => baza.ProductPriceHistory
            .CountAsync(red => red.ProductVariant!.ProductId == produkt));

    private Task DobaviVariantiAsync(params ProductVariant[] varianti) =>
        _fabrika.VBazataAsync(baza =>
        {
            for (var nomer = 0; nomer < varianti.Length; nomer++)
            {
                varianti[nomer].SortOrder = nomer + 1;
                baza.ProductVariants.Add(varianti[nomer]);
            }

            return baza.SaveChangesAsync();
        });

    private static ProductVariant Variant(
        Guid produkt, string podpis, decimal cena, int nalichnost, bool aktiven = true) => new()
        {
            Id = Guid.CreateVersion7(),
            ProductId = produkt,
            AxisKey = podpis,
            Price = cena,
            Stock = nalichnost,
            IsActive = aktiven,
        };
}
