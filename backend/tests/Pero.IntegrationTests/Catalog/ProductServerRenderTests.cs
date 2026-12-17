using System.Net;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Сървърното рендиране на продуктовата страница (Етап 8.6, решения Р1 и Р67).
///
/// Критерий 7 на етапа: страница с изключен JavaScript съдържа галерията,
/// цената, вариантите, спецификациите и правните данни. Затова тук се чете
/// HTML, не JSON — точно каквото вижда роботът и посетителят без JavaScript.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductServerRenderTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductServerRenderTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Stranicata_bez_javascript_nosi_imeto_markata_i_cenata()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/produkt/{scena.PisalkaSlug}");

        Assert.Contains("<h1>Писалка k8</h1>", html);
        Assert.Contains("Марка k8", html);
        Assert.Contains("100,00 €", html);
    }

    /// <summary>
    /// Р48: двойното обозначаване е правно изискване за ВСЯКО показване на
    /// цена, значи и за страницата без JavaScript.
    /// </summary>
    [Fact]
    public async Task Cenata_e_v_dvete_valuti_i_bez_javascript()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/produkt/{scena.PisalkaSlug}");

        // Изписано, не изчислено: `ToString("N2")` в теста би ползвало
        // културата на ТЕСТОВИЯ процес (инвариантната) и би чакало „195.58“,
        // докато страницата пише „195,58“. Тест, който повтаря форматирането
        // на кода, не проверява формата — той го преписва.
        Assert.Contains("195,58 лв.", html);
    }

    /// <summary>
    /// Критерий 4: зачертаната цена и обяснението ѝ. Текстът „най-ниска цена
    /// за последните 30 дни“ не е украса — той е самото правно изискване.
    /// </summary>
    [Fact]
    public async Task Zachertanata_cena_nosi_obyasnenieto_si()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/produkt/{scena.PisalkaSlug}");

        Assert.Contains("130,00 €", html);
        Assert.Contains("последните 30 дни", html);
    }

    [Fact]
    public async Task Galeriyata_e_v_html_a_s_rolite_si()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/produkt/{scena.PisalkaSlug}");

        Assert.Contains("/media/", html);
        Assert.Contains("Мащабна референция", html);
    }

    /// <summary>
    /// Р75 и Р76: вариациите са бутони (тук връзки), а невъзможното
    /// съчетание е ВИДИМО и неактивно. Скритият бутон кара посетителя да
    /// мисли, че цветът изобщо го няма в магазина.
    /// </summary>
    [Fact]
    public async Task Variaciite_sa_vrazki_a_nevazmozhnoto_e_vidimo_i_neaktivno()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/produkt/{scena.PisalkaSlug}?variant={scena.SkuSinEF}");

        Assert.Contains("aria-disabled=\"true\"", html);
        Assert.Contains("няма такова съчетание", html);
        Assert.Contains("aria-current=\"true\"", html);
    }

    [Fact]
    public async Task Specifikaciite_i_pravnite_danni_sa_v_html_a()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/produkt/{scena.PisalkaSlug}");

        Assert.Contains("Спецификации", html);
        Assert.Contains("139 мм", html);
        Assert.Contains("Производител k8", html);
        Assert.Contains("Отговорно лице k8", html);
    }

    /// <summary>
    /// Критерий 12 в HTML: консумативът не показва гравиране, а показва
    /// „подходящо за“ — обърнатото четене на същата таблица (Р44).
    /// </summary>
    [Fact]
    public async Task Konsumativat_pokazva_podhodyashto_za_a_ne_gravirane()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/produkt/{scena.PatroncheSlug}");

        Assert.DoesNotContain("<h2>Гравиране</h2>", html);
        Assert.Contains("Подходящо за", html);
        Assert.Contains($"/produkt/{scena.PisalkaSlug}", html);
    }

    [Fact]
    public async Task Pisalkata_pokazva_gravirane_i_savmestimi()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/produkt/{scena.PisalkaSlug}");

        Assert.Contains("<h2>Гравиране</h2>", html);
        Assert.Contains("Съвместими консумативи", html);
        Assert.Contains("правото на отказ не се прилага", html);
    }

    // --- Разметката --------------------------------------------------------

    /// <summary>
    /// Критерий 9: `Product` с `AggregateOffer`, защото вариантите са на
    /// различни цени. Един `Offer` би обещал цената на избрания вариант за
    /// всеки вариант.
    /// </summary>
    [Fact]
    public async Task Razmetkata_e_Product_s_AggregateOffer_pri_diapazon()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/produkt/{scena.PisalkaSlug}");

        Assert.Contains("\"@type\":\"Product\"", html);
        Assert.Contains("\"@type\":\"AggregateOffer\"", html);
        Assert.Contains("\"lowPrice\":100", html);
        Assert.Contains("\"highPrice\":120", html);
        Assert.Contains("\"priceCurrency\":\"EUR\"", html);
    }

    [Fact]
    public async Task Pri_edna_cena_razmetkata_e_Offer()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/produkt/{scena.AksesoarSlug}");

        Assert.Contains("\"@type\":\"Offer\"", html);
        Assert.DoesNotContain("AggregateOffer", html);
    }

    /// <summary>
    /// Без `aggregateRating`: отзивите идват в Етап 16, а оценка без отзиви е
    /// точно онова, за което валидаторът на Google се оплаква.
    /// </summary>
    [Fact]
    public async Task Razmetkata_nyama_ocenka_dokato_nyama_otzivi()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/produkt/{scena.PisalkaSlug}");

        Assert.DoesNotContain("aggregateRating", html);
        Assert.DoesNotContain("\"review\"", html);
    }

    // --- Трите отговора ----------------------------------------------------

    /// <summary>
    /// Критерий 8 и Р41: **410 СЪС страница**. Статусът казва на търсачката
    /// „няма да се върне“, страницата казва на човека къде да отиде —
    /// празният 410 е верен към робота и безполезен за посетителя.
    /// </summary>
    [Fact]
    public async Task Svaleniyat_produkt_dava_410_sas_stranica()
    {
        var (klient, scena) = await ScenaAsync();

        using var otgovor = await klient.GetAsync($"/produkt/{scena.SvalenSlug}");
        var html = await otgovor.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Gone, otgovor.StatusCode);
        Assert.Contains("вече не се продава", html);
        Assert.Contains("noindex", html);
    }

    /// <summary>
    /// Критерий 8 докрай: 410 с АЛТЕРНАТИВИ, не само с текст. Страницата дълго
    /// казваше „вижте какво друго предлагаме“ и не показваше нищо — обещание,
    /// което сама не изпълнява. Алтернативите са от същата категория (Р82) и
    /// идват от същата заявка като на продуктовата страница.
    /// </summary>
    [Fact]
    public async Task Stranicata_na_410_nosi_alternativi()
    {
        var (klient, scena) = await ScenaAsync();

        using var otgovor = await klient.GetAsync($"/produkt/{scena.SvalenSlug}");
        var html = await otgovor.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Gone, otgovor.StatusCode);
        Assert.Contains($"/produkt/{scena.PisalkaSlug}", html);
    }

    [Fact]
    public async Task Nepoznat_adres_dava_404()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/produkt/k8-nyama-go");

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
    }

    /// <summary>
    /// Черновата се ОТВАРЯ — човекът трябва да я види, преди да публикува —
    /// но носи `noindex`. Същото правило като в Етап 6.
    /// </summary>
    [Fact]
    public async Task Chernovata_se_otvarya_s_noindex()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/produkt/{scena.ChernovaSlug}");

        Assert.Contains("Чернова k8", html);
        Assert.Contains("noindex", html);
    }

    // --- Обхватите без JavaScript ------------------------------------------

    /// <summary>
    /// Дългът от Етап 7: трите адреса вече имат съдържание, не само глава.
    /// </summary>
    [Fact]
    public async Task Markata_i_seriyata_veche_nosyat_spisak()
    {
        var (klient, scena) = await ScenaAsync();

        var marka = await HtmlAsync(klient, $"/marka/{scena.MarkaSlug}");
        var seriya = await HtmlAsync(klient, $"/marka/{scena.MarkaSlug}/{scena.SeriyaSlug}");

        Assert.Contains("<ol id=\"spisak\">", marka);
        Assert.Contains($"/produkt/{scena.PisalkaSlug}", marka);

        Assert.Contains("<ol id=\"spisak\">", seriya);
        Assert.Contains($"/produkt/{scena.PisalkaSlug}", seriya);
    }

    /// <summary>
    /// Вариантът по подразбиране е първият НАЛИЧЕН по смислена подредба, а не
    /// какъвто база данни върне. Сцената има три варианта с нулева подредба:
    /// „k8-CH-EF“ (100 лв., наличен), „k8-CH-M“ (120 лв., изчерпан) и
    /// „k8-SI-EF“ (110 лв., наличен). При подредба само по идентификатор
    /// страницата се отваряше ту на единия, ту на другия — Guid v7 са
    /// нарастващи по милисекунда, а трите варианта се записват в една и съща.
    /// </summary>
    [Fact]
    public async Task Variantat_po_podrazbirane_ne_zavisi_ot_reda_na_zapis()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/produkt/{scena.PisalkaSlug}");

        Assert.Contains("<strong>100,00 €</strong>", html);
        Assert.Contains(scena.SkuCherenEF, html);
        Assert.DoesNotContain("<strong>110,00 €</strong>", html);
    }

    private async Task<(HttpClient Klient, ProduktScena Scena)> ScenaAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var scena = await ProduktScenata.Vzemi(_fabrika);

        return (klient, scena);
    }

    private static async Task<string> HtmlAsync(HttpClient klient, string adres)
    {
        using var otgovor = await klient.GetAsync(adres);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadAsStringAsync();
    }
}
