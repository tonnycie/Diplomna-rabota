using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Сървърното рендиране (Етап 7.6, решения Р1 и Р67).
///
/// Това е тестът на т. 1.5 от образеца: страницата трябва да носи продуктите,
/// трохите, H1-а и броя БЕЗ JavaScript. Затова тук не се чете JSON, а самият
/// HTML — точно каквото вижда роботът и посетителят с изключен JavaScript.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CatalogServerRenderTests
{
    private readonly PeroApiFactory _fabrika;

    public CatalogServerRenderTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    /// <summary>Критерий 7: списъкът е в HTML-а.</summary>
    [Fact]
    public async Task Stranicata_bez_javascript_nosi_h1_broya_i_produktite()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/kategoriya/{scena.PeroderzhkiSlug}");

        Assert.Contains("<h1>Перодръжки k7</h1>", html);
        Assert.Contains("от <strong>4</strong> продукта", html);
        Assert.Contains($"/produkt/{KatalogScenata.Prefiks}-pisalka-a", html);
        Assert.Contains("Писалка A k7", html);
    }

    [Fact]
    public async Task Trohite_sa_v_html_a()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/kategoriya/{scena.PeroderzhkiSlug}");

        Assert.Contains("aria-label=\"Трохи\"", html);
        Assert.Contains($"/kategoriya/{scena.KoreniyaSlug}", html);
    }

    /// <summary>
    /// Най-важният тест на Р67: ДВЕТЕ рендирания казват едно и също. Списъкът
    /// от HTML-а се сравнява с отговора на API-то по БРОЙ и РЕД — защото
    /// картата се описва на две места и точно там се разминават.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("?sort=cena-nagore")]
    [InlineData("?sort=cena-nadolu")]
    [InlineData("?sort=nay-novi")]
    public async Task Html_at_i_API_to_davat_edin_i_sasht_red(string parametri)
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/kategoriya/{scena.PeroderzhkiSlug}{parametri}");
        var otHtml = SlugoveOtHtml(html);

        using var otgovor = await klient.GetAsync(
            $"/api/catalog/category/{scena.PeroderzhkiSlug}{parametri}");

        var stranica = await otgovor.Content.ReadFromJsonAsync<KatalogStranicaTyalo>();
        var otApi = stranica!.Items.Select(karta => karta.Slug).ToList();

        Assert.NotEmpty(otHtml);
        Assert.Equal(otApi, otHtml);
    }

    /// <summary>
    /// Р62: под бутона „Зареди още“ стои ИСТИНСКА връзка `?page=2` — за
    /// робота, за споделянето и за посетителя без JavaScript.
    /// </summary>
    [Fact]
    public async Task Pod_spisaka_ima_istinska_vrazka_kam_vtorata_stranica()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/kategoriya/{scena.RoleriSlug}");

        Assert.Contains($"/kategoriya/{scena.RoleriSlug}?page=2", html);
        Assert.Contains("rel=\"next\"", html);
    }

    /// <summary>
    /// Връзката към следващата страница пази филтрите и подредбата: страница
    /// 2 на ДРУГ списък е друга страница.
    /// </summary>
    [Fact]
    public async Task Vrazkata_kam_sledvashtata_stranica_pazi_filtrite()
    {
        var (klient, scena) = await ScenaAsync();

        // Интервалът е 0–100 €, не 0–50: ролерите са с цени 11…70, значи под
        // 50 € остават 39 продукта — една страница, а връзка „следваща“ там
        // няма и тестът би твърдял нещо за страница, която не съществува.
        var html = await HtmlAsync(
            klient, $"/kategoriya/{scena.RoleriSlug}?cena=0-100&sort=cena-nagore");

        Assert.Contains("cena=0-100", html);
        Assert.Contains("sort=cena-nagore", html);
        Assert.Contains("page=2", html);
    }

    /// <summary>
    /// Критерий 11: `CollectionPage` с `ItemList`. `numberOfItems` е броят на
    /// ТАЗИ страница, а позицията е в целия списък — на страница 2 първият
    /// продукт е 49-и.
    /// </summary>
    [Fact]
    public async Task Razmetkata_nosi_CollectionPage_i_ItemList()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/kategoriya/{scena.PeroderzhkiSlug}");

        Assert.Contains("\"@type\":\"CollectionPage\"", html);
        Assert.Contains("\"@type\":\"ItemList\"", html);
        Assert.Contains("\"numberOfItems\":4", html);
        Assert.Contains("\"position\":1", html);

        var vtora = await HtmlAsync(klient, $"/kategoriya/{scena.RoleriSlug}?page=2");

        Assert.Contains("\"numberOfItems\":12", vtora);
        Assert.Contains("\"position\":49", vtora);
    }

    [Fact]
    public async Task Filtriranata_stranica_e_noindex_follow()
    {
        var (klient, scena) = await ScenaAsync();

        var chista = await HtmlAsync(klient, $"/kategoriya/{scena.PeroderzhkiSlug}");
        var filtrirana = await HtmlAsync(
            klient, $"/kategoriya/{scena.PeroderzhkiSlug}?{KatalogScenata.Prefiks}-cvyat=cheren");

        Assert.Contains("name=\"robots\" content=\"index, follow\"", chista);
        Assert.Contains("name=\"robots\" content=\"noindex, follow\"", filtrirana);
    }

    /// <summary>
    /// Филтрите работят и БЕЗ JavaScript: отметките са форма с метод GET, а
    /// адресът, който тя праща, е същият, който React ползва. Филтър, който
    /// без JavaScript не работи, е половин страница.
    /// </summary>
    [Fact]
    public async Task Filtrite_sa_forma_s_metod_get()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/kategoriya/{scena.PeroderzhkiSlug}");

        Assert.Contains("<form method=\"get\"", html);
        Assert.Contains($"name=\"{KatalogScenata.Prefiks}-cvyat\"", html);
        Assert.Contains("type=\"checkbox\"", html);
    }

    /// <summary>
    /// Опция с нула съвпадения е `disabled` в HTML-а — критерий 3 важи и за
    /// страницата без JavaScript.
    /// </summary>
    [Fact]
    public async Task Opciya_s_nula_e_disabled_v_html_a()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/kategoriya/{scena.PeroderzhkiSlug}");

        Assert.Contains("disabled=\"disabled\"", html);
    }

    [Fact]
    public async Task Prazniyat_rezultat_predlaga_mahane_na_po_edin_filtar()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(
            klient,
            $"/kategoriya/{scena.PeroderzhkiSlug}"
            + $"?{KatalogScenata.Prefiks}-cvyat=zelen&{KatalogScenata.Prefiks}-material=smola");

        Assert.Contains("Няма продукти с тази комбинация", html);
        Assert.Contains("Премахни „Зелен“", html);
        Assert.Contains("Премахни „Смола“", html);
        Assert.Contains("Изчисти всички филтри", html);
    }

    /// <summary>
    /// Р71: въведението е горе, останалото под списъка — и двете в HTML-а, в
    /// този ред.
    /// </summary>
    [Fact]
    public async Task Vavedenieto_e_predi_spisaka_a_ostatakat_sled_nego()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(klient, $"/kategoriya/{scena.KoreniyaSlug}");

        var vavedenie = html.IndexOf("Втора част от въведението", StringComparison.Ordinal);
        var spisak = html.IndexOf("<ol id=\"spisak\">", StringComparison.Ordinal);
        var dolu = html.IndexOf("Трета, която трябва да падне", StringComparison.Ordinal);

        Assert.True(vavedenie > 0);
        Assert.True(spisak > vavedenie);
        Assert.True(dolu > spisak);
    }

    [Fact]
    public async Task Stranicata_s_rezultati_ot_tarsene_se_rendira_i_e_noindex()
    {
        var (klient, _) = await ScenaAsync();

        var html = await HtmlAsync(klient, "/tarsene?q=" + Uri.EscapeDataString("Писалка A k7"));

        Assert.Contains("Резултати за", html);
        Assert.Contains($"/produkt/{KatalogScenata.Prefiks}-pisalka-a", html);
        Assert.Contains("name=\"robots\" content=\"noindex, follow\"", html);
    }

    [Fact]
    public async Task Nepoznata_kategoriya_dava_404_i_bez_javascript()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/kategoriya/nyama-takava-k7");

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
    }

    /// <summary>
    /// Адрес с непозната подредба НЕ дава бяла страница: главата си е на
    /// мястото, списък няма. През API-то същият адрес дава 400 с код —
    /// отговорът там е за програма, тук за човек.
    /// </summary>
    [Fact]
    public async Task Nepoznata_podredba_ne_chupi_stranicata()
    {
        var (klient, scena) = await ScenaAsync();

        var html = await HtmlAsync(
            klient, $"/kategoriya/{scena.PeroderzhkiSlug}?sort=populyarnost");

        Assert.Contains("Перодръжки k7", html);
        Assert.DoesNotContain("<ol id=\"spisak\">", html);
    }

    private async Task<(HttpClient Klient, KatalogScena Scena)> ScenaAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var scena = await KatalogScenata.Vzemi(_fabrika);

        return (klient, scena);
    }

    private static async Task<string> HtmlAsync(HttpClient klient, string adres)
    {
        using var otgovor = await klient.GetAsync(adres);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Equal("text/html", otgovor.Content.Headers.ContentType?.MediaType);

        return await otgovor.Content.ReadAsStringAsync();
    }

    /// <summary>
    /// Slug-овете на продуктите от HTML-а, в реда на появяването им. Чете се
    /// от решетката (`&lt;ol id="spisak"&gt;`), за да не хване връзките от
    /// предложенията при празен резултат.
    /// </summary>
    private static List<string> SlugoveOtHtml(string html)
    {
        var nachalo = html.IndexOf("<ol id=\"spisak\">", StringComparison.Ordinal);

        if (nachalo < 0)
        {
            return [];
        }

        var kray = html.IndexOf("</ol>", nachalo, StringComparison.Ordinal);
        var reshetka = html[nachalo..kray];

        return Regex
            .Matches(reshetka, "/produkt/([a-z0-9-]+)")
            .Select(savpadenie => savpadenie.Groups[1].Value)
            .Distinct()
            .ToList();
    }
}
