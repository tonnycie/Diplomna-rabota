using System.Net;
using System.Net.Http.Json;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Продуктовата страница (Етап 8.2–8.4): какво връща една заявка и какво
/// става при трите отказа.
///
/// Всичко е АНОНИМНО, като каталога: продуктовата страница е публична.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductPageTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductPageTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Stranicata_se_otvarya_anonimno_s_edna_zayavka()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug);

        Assert.Equal(scena.PisalkaId, stranica.Id);
        Assert.Equal("Писалка k8", stranica.Name);
        Assert.Equal("Марка k8", stranica.BrandName);
        Assert.Equal("Серия k8", stranica.SeriesName);
        Assert.Equal($"/produkt/{scena.PisalkaSlug}", stranica.Url);
    }

    /// <summary>
    /// Етикетът на типа идва от СЪРВЪРА (`ProductKindLabel`), не от React:
    /// страницата без JavaScript инак би показвала „Instrument“.
    /// </summary>
    [Fact]
    public async Task Tipat_idva_s_etiketa_si_na_balgarski()
    {
        var (klient, scena) = await ScenaAsync();

        var pisalka = await StranicaAsync(klient, scena.PisalkaSlug);
        var patronche = await StranicaAsync(klient, scena.PatroncheSlug);

        Assert.Equal("Instrument", pisalka.Kind);
        Assert.Equal("Писалка", pisalka.KindLabel);
        Assert.Equal("Консуматив", patronche.KindLabel);
    }

    /// <summary>
    /// Секция 0.3: около 1 от 3 посетители влиза направо на продуктова
    /// страница. За него трохите са единственият контекст, затова носят и
    /// марката със серията, които каталожната пътека не казва.
    /// </summary>
    [Fact]
    public async Task Trohite_nosyat_kategoriyata_markata_seriyata_i_produkta()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug);
        var adresi = stranica.Breadcrumbs.Select(troha => troha.Url).ToList();

        Assert.Contains($"/kategoriya/{scena.KategoriyaSlug}", adresi);
        Assert.Contains($"/marka/{scena.MarkaSlug}", adresi);
        Assert.Contains($"/marka/{scena.MarkaSlug}/{scena.SeriyaSlug}", adresi);
        Assert.Equal($"/produkt/{scena.PisalkaSlug}", adresi[^1]);
    }

    // --- Вариантите --------------------------------------------------------

    /// <summary>
    /// Критерий 1: продукт с два цвята и две пера показва ДВЕ групи бутони,
    /// а не четири продукта.
    /// </summary>
    [Fact]
    public async Task Dvete_osi_davat_dve_grupi_butoni()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug);

        Assert.Equal(2, stranica.Axes.Length);
        Assert.True(stranica.HasVariantChoice);
        Assert.Contains(stranica.Axes, os => os.AttributeId == scena.CvyatId);
        Assert.Contains(stranica.Axes, os => os.AttributeId == scena.PeroId);
    }

    /// <summary>
    /// Критерий 3 и Р76: „син + M“ го няма изобщо, „черен + M“ е изчерпан.
    /// Двете се рисуват различно, затова са различни състояния.
    /// </summary>
    [Fact]
    public async Task Nevazmozhnoto_sachetanie_se_razlichava_ot_izcherpanoto()
    {
        var (klient, scena) = await ScenaAsync();

        var sSin = await StranicaAsync(klient, scena.PisalkaSlug, scena.SkuSinEF);
        var sCheren = await StranicaAsync(klient, scena.PisalkaSlug, scena.SkuCherenEF);

        Assert.Equal("Impossible", Stoynost(sSin, scena.PeroId, scena.MId).State);
        Assert.Equal("OutOfStock", Stoynost(sCheren, scena.PeroId, scena.MId).State);
    }

    /// <summary>
    /// Невъзможната стойност никъде не води (Р76), а изчерпаната води към
    /// своя вариант: изчерпаното е състояние на наличността, не на матрицата,
    /// и страницата му казва „изчерпан“, вместо да го скрива.
    ///
    /// Полето е важно точно заради двете рендирания: Razor рисува
    /// невъзможното като неактивен надпис, а React чете `VariantSku`. Докато
    /// услугата даваше номер и за невъзможното, двете показваха различно — и
    /// критерий 7 („същото без JavaScript“) падаше заради едно поле.
    /// </summary>
    [Fact]
    public async Task Nevazmozhnata_stoynost_nikade_ne_vodi()
    {
        var (klient, scena) = await ScenaAsync();

        var sSin = await StranicaAsync(klient, scena.PisalkaSlug, scena.SkuSinEF);
        var sCheren = await StranicaAsync(klient, scena.PisalkaSlug, scena.SkuCherenEF);

        Assert.Null(Stoynost(sSin, scena.PeroId, scena.MId).VariantSku);
        Assert.Equal(scena.SkuCherenM, Stoynost(sCheren, scena.PeroId, scena.MId).VariantSku);
    }

    /// <summary>
    /// О33 за вариантите: изборът на цвят НЕ прави останалите цветове
    /// невъзможни — своята ос не се брои срещу себе си. Инак вторият цвят
    /// става недостижим и посетителят трябва да нулира избора си.
    /// </summary>
    [Fact]
    public async Task Izborat_na_cvyat_ne_zanulyava_ostanalite_cvetove()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug, scena.SkuCherenEF);

        Assert.Equal("Available", Stoynost(stranica, scena.CvyatId, scena.SinId).State);
        Assert.True(Stoynost(stranica, scena.CvyatId, scena.CherenId).Selected);
    }

    [Fact]
    public async Task Artikulniyat_nomer_ot_adresa_izbira_varianta()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug, scena.SkuSinEF);

        Assert.Equal(scena.SkuSinEF, stranica.Variant!.Sku);
        Assert.Equal(110m, stranica.Variant.Price);
    }

    /// <summary>
    /// Непознат артикулен номер НЕ е отказ: стара връзка към изваден вариант
    /// не бива да е задънен край. Страницата се отваря с подразбирането.
    /// </summary>
    [Fact]
    public async Task Nepoznat_artikulen_nomer_ne_e_otkaz()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug, "k8-nyama-takav");

        Assert.NotNull(stranica.Variant);
        Assert.True(stranica.Variant!.InStock);
    }

    /// <summary>
    /// Страница, която се отваря на изчерпан вариант, изглежда като изчерпан
    /// продукт — а проучването брои точно това за „задънен край“.
    /// </summary>
    [Fact]
    public async Task Bez_izbor_se_otvarya_nalichen_variant()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug);

        Assert.True(stranica.Variant!.InStock);
        Assert.NotEqual(scena.SkuCherenM, stranica.Variant.Sku);
    }

    [Fact]
    public async Task Cenata_idva_i_v_leva_ot_sarvara()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug, scena.SkuCherenEF);

        Assert.Equal(100m, stranica.Variant!.Price);
        Assert.Equal(Math.Round(100m * 1.95583m, 2), stranica.Variant.PriceBgn);
    }

    /// <summary>
    /// Критерий 4 и Р78: зачертаното е НАЙ-НИСКАТА цена от последните 30 дни
    /// (130), а не най-високата (140) и не „редовната“.
    /// </summary>
    [Fact]
    public async Task Zachertanata_cena_e_nay_niskata_ot_trideset_dni()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug, scena.SkuCherenEF);

        Assert.Equal(130m, stranica.Variant!.ReferencePrice);
        Assert.Equal(23, stranica.Variant.DiscountPercent);
    }

    /// <summary>
    /// Вариант без история няма зачертана цена: нов продукт не може да е
    /// намален — няма спрямо какво.
    /// </summary>
    [Fact]
    public async Task Bez_istoriya_nyama_zachertana_cena()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug, scena.SkuSinEF);

        Assert.Null(stranica.Variant!.ReferencePrice);
        Assert.Null(stranica.Variant.DiscountPercent);
    }

    [Fact]
    public async Task Izcherpaniyat_variant_go_kazva()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug, scena.SkuCherenM);

        Assert.False(stranica.Variant!.InStock);
        Assert.Equal(0, stranica.Variant.Stock);
        Assert.True(stranica.AnyInStock);
    }

    private static ProduktOsStoynostTyalo Stoynost(
        VitrinaProduktTyalo stranica,
        Guid os,
        Guid stoynost) =>
        stranica.Axes
            .First(red => red.AttributeId == os)
            .Values
            .First(red => red.Id == stoynost);

    private async Task<(HttpClient Klient, ProduktScena Scena)> ScenaAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var scena = await ProduktScenata.Vzemi(_fabrika);

        return (klient, scena);
    }

    private static async Task<VitrinaProduktTyalo> StranicaAsync(
        HttpClient klient,
        string slug,
        string? variant = null)
    {
        var adres = $"/api/catalog/product/{slug}"
            + (variant is null ? string.Empty : $"?variant={Uri.EscapeDataString(variant)}");

        using var otgovor = await klient.GetAsync(adres);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<VitrinaProduktTyalo>()
            ?? throw new InvalidOperationException("Страницата не върна тяло.");
    }
}
