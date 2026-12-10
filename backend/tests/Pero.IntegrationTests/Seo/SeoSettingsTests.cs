using System.Net;
using System.Net.Http.Json;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Seo;

/// <summary>
/// SEO настройките (Етап 6.2): шаблоните, предпазителите и прегледът.
///
/// Всеки тест връща настройките, които е сменил, към предишното им състояние:
/// таблицата `SiteSettings` е ЕДНА за целия набор и шаблон, оставен от един
/// тест, би сменил заглавията, които друг проверява.
/// </summary>
[Collection(ApiCollection.Ime)]
public class SeoSettingsTests
{
    private readonly PeroApiFactory _fabrika;

    public SeoSettingsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Nastroykite_se_chetat_s_podrazbiraniya()
    {
        var (klient, token) = await AdminAsync();

        var nastroyki = await ProchetiAsync(klient, token);

        // Седем вида страници, всеки с позволените си променливи и с
        // подразбиране. Панелът ги рисува оттук, не от свой списък.
        Assert.Equal(7, nastroyki.Templates.Length);

        var produkt = Shablon(nastroyki, "Product");

        Assert.Contains("brand", produkt.Variables);
        Assert.Contains("{{name}}", produkt.TitleDefault);
        Assert.NotEmpty(nastroyki.RobotsDefault);
        Assert.Contains("Disallow: /api/", nastroyki.RobotsTxt);
    }

    [Fact]
    public async Task Zapisaniyat_shablon_se_vrashta()
    {
        var (klient, token) = await AdminAsync();
        var predi = await ProchetiAsync(klient, token);

        try
        {
            var sled = await ZapishiAsync(klient, token, predi, zaglavieNaProdukt: "{{name}} от {{brand}}");

            Assert.Equal("{{name}} от {{brand}}", Shablon(sled, "Product").Title);
        }
        finally
        {
            await ZapishiAsync(klient, token, predi);
        }
    }

    [Fact]
    public async Task Nepoznata_promenliva_v_shablon_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var predi = await ProchetiAsync(klient, token);

        var (kod, telo) = await OpitayAsync(klient, token, predi, zaglavieNaProdukt: "{{name}} — {{brnd}}");

        // Шаблон, който тихо слага „{{brnd}}“ в заглавието на двеста
        // продукта, е по-лош от отказ.
        Assert.Equal(HttpStatusCode.BadRequest, kod);
        Assert.Contains("brnd", telo);

        var sled = await ProchetiAsync(klient, token);

        Assert.Equal(Shablon(predi, "Product").Title, Shablon(sled, "Product").Title);
    }

    [Fact]
    public async Task Promenliva_ot_drug_vid_stranica_se_otkazva()
    {
        var (klient, token) = await AdminAsync();
        var predi = await ProchetiAsync(klient, token);

        // „brand“ значи нещо в продуктовата страница и нищо в началната.
        var (kod, _) = await OpitayAsync(
            klient, token, predi, zaglavieNaNachalna: "{{site}} — {{brand}}");

        Assert.Equal(HttpStatusCode.BadRequest, kod);
    }

    [Fact]
    public async Task Disallow_vsichko_se_otkazva_bez_potvarzhdenie()
    {
        var (klient, token) = await AdminAsync();
        var predi = await ProchetiAsync(klient, token);

        var robots = "User-agent: *\nDisallow: /";

        var (kod, telo) = await OpitayAsync(klient, token, predi, robots: robots);

        // Най-скъпата възможна печатна грешка в този екран.
        Assert.Equal(HttpStatusCode.BadRequest, kod);
        Assert.Contains("seo.robots_blocks_everything", telo);

        try
        {
            var (sKod, _) = await OpitayAsync(
                klient, token, predi, robots: robots, potvardi: true);

            Assert.Equal(HttpStatusCode.OK, sKod);

            var sled = await ProchetiAsync(klient, token);

            Assert.Equal(robots, sled.RobotsTxt);
        }
        finally
        {
            await ZapishiAsync(klient, token, predi);
        }
    }

    [Fact]
    public async Task Prazna_stoynost_vrashta_podrazbiraneto()
    {
        var (klient, token) = await AdminAsync();
        var predi = await ProchetiAsync(klient, token);

        try
        {
            await ZapishiAsync(klient, token, predi, robots: "User-agent: *\nAllow: /");

            var sled = await ZapishiAsync(klient, token, predi, robots: "   ");

            Assert.Equal(sled.RobotsDefault, sled.RobotsTxt);
        }
        finally
        {
            await ZapishiAsync(klient, token, predi);
        }
    }

    [Fact]
    public async Task Proizhod_s_pat_se_otkazva_a_profil_s_pat_minava()
    {
        var (klient, token) = await AdminAsync();
        var predi = await ProchetiAsync(klient, token);

        var (kod, _) = await OpitayAsync(
            klient, token, predi, proizhod: "https://pero.bg/magazin");

        Assert.Equal(HttpStatusCode.BadRequest, kod);

        try
        {
            // Профилите ИМАТ път: https://facebook.com/pero.
            var profil = new[] { "https://facebook.com/pero" };

            var sled = await ZapishiAsync(klient, token, predi, profili: profil);

            Assert.Equal(profil, sled.Organization.SameAs);
        }
        finally
        {
            await ZapishiAsync(klient, token, predi);
        }
    }

    [Fact]
    public async Task Pregledat_popalva_shablona_s_istinski_produkt()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ProduktAsync(klient, token, "se1");

        var pregled = await PregledAsync(klient, token, "Product", scena.Produkt);

        Assert.Equal(scena.Ime, pregled.Name);
        Assert.Contains(scena.Ime, pregled.Title);
        Assert.True(pregled.TitleFromTemplate);
        Assert.Equal($"/produkt/se1-produkt", pregled.Path);
    }

    [Fact]
    public async Task Svoeto_meta_zaglavie_bie_shablona()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ProduktAsync(klient, token, "se2", metaZaglavie: "Своето заглавие");

        var pregled = await PregledAsync(klient, token, "Product", scena.Produkt);

        Assert.Equal("Своето заглавие", pregled.Title);
        Assert.False(pregled.TitleFromTemplate);
    }

    [Fact]
    public async Task Nepoznat_vid_stranica_v_pregleda_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/seo/preview?kind=Nyama", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("seo.unknown_page_kind", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Redaktorat_ne_promenya_nastroykite_no_vizhda_pregleda()
    {
        var klient = await _fabrika.KlientAsync();
        var admin = await klient.VlezAsync(PeroApiFactory.AdminImeyl);
        var redaktor = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        var predi = await ProchetiAsync(klient, admin.AccessToken);

        var cheteKod = await KodAsync(klient, redaktor.AccessToken, "/api/seo/settings");
        var (pisheKod, _) = await OpitayAsync(klient, redaktor.AccessToken, predi);
        var pregledKod = await KodAsync(klient, redaktor.AccessToken, "/api/seo/preview?kind=Home");

        // Shablonat vazhi za celiya magazin, zatova politikata mu e
        // administrator. Pregledat samo pokazva kak bi izglezhdalo zaglavieto,
        // tay che e za celiya ekip: dvete politiki stoyat na edin kontroler.
        Assert.Equal(HttpStatusCode.Forbidden, cheteKod);
        Assert.Equal(HttpStatusCode.Forbidden, pisheKod);
        Assert.Equal(HttpStatusCode.OK, pregledKod);
    }

    // --- Помощници ------------------------------------------------------

    private sealed record Scena(Guid Produkt, string Ime);

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static async Task<HttpStatusCode> KodAsync(
        HttpClient klient,
        string token,
        string pat)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(HttpMethod.Get, pat, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.StatusCode;
    }

    private static SeoShablonTyalo Shablon(SeoNastroykiTyalo nastroyki, string vid) =>
        nastroyki.Templates.Single(red => red.Kind == vid);

    private static async Task<SeoNastroykiTyalo> ProchetiAsync(HttpClient klient, string token)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/seo/settings", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<SeoNastroykiTyalo>()
            ?? throw new InvalidOperationException("Настройките не върнаха тяло.");
    }

    /// <summary>
    /// Тялото на заявката: всички шаблони се пращат наведнъж, както екранът
    /// ги праща. Подадените стойности подменят онова, което идва от прочита.
    /// </summary>
    private static object Telo(
        SeoNastroykiTyalo osnova,
        string? zaglavieNaProdukt = null,
        string? zaglavieNaNachalna = null,
        string? robots = null,
        string? proizhod = null,
        string[]? profili = null,
        bool potvardi = false)
    {
        var shabloni = osnova.Templates
            .Select(red => new
            {
                kind = red.Kind,
                title = red.Kind switch
                {
                    "Product" when zaglavieNaProdukt is not null => zaglavieNaProdukt,
                    "Home" when zaglavieNaNachalna is not null => zaglavieNaNachalna,
                    _ => red.Title,
                },
                description = red.Description,
            })
            .ToArray();

        return new
        {
            templates = shabloni,
            alternateName = osnova.Site.AlternateName,
            canonicalOrigin = proizhod ?? osnova.Site.CanonicalOrigin,
            legalName = osnova.Organization.LegalName,
            vatId = osnova.Organization.VatId,
            logoMediaAssetId = osnova.Organization.LogoMediaAssetId,
            city = osnova.Organization.City,
            postalCode = osnova.Organization.PostalCode,
            country = osnova.Organization.Country,
            sameAs = profili ?? osnova.Organization.SameAs,
            robotsTxt = robots ?? osnova.RobotsTxt,
            indexDrafts = osnova.IndexDrafts,
            indexFiltered = osnova.IndexFiltered,
            confirmRobotsBlocksAll = potvardi,
        };
    }

    private static async Task<SeoNastroykiTyalo> ZapishiAsync(
        HttpClient klient,
        string token,
        SeoNastroykiTyalo osnova,
        string? zaglavieNaProdukt = null,
        string? robots = null,
        string[]? profili = null)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            "/api/seo/settings",
            Telo(osnova, zaglavieNaProdukt, robots: robots, profili: profili),
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<SeoNastroykiTyalo>()
            ?? throw new InvalidOperationException("Записът не върна тяло.");
    }

    private static async Task<(HttpStatusCode Kod, string Telo)> OpitayAsync(
        HttpClient klient,
        string token,
        SeoNastroykiTyalo osnova,
        string? zaglavieNaProdukt = null,
        string? zaglavieNaNachalna = null,
        string? robots = null,
        string? proizhod = null,
        bool potvardi = false)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            "/api/seo/settings",
            Telo(osnova, zaglavieNaProdukt, zaglavieNaNachalna, robots, proizhod, potvardi: potvardi),
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        return (otgovor.StatusCode, await otgovor.Content.ReadAsStringAsync());
    }

    private static async Task<SeoPregledTyalo> PregledAsync(
        HttpClient klient,
        string token,
        string vid,
        Guid? id = null)
    {
        var adres = $"/api/seo/preview?kind={vid}" + (id is { } zapis ? $"&id={zapis}" : string.Empty);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(HttpMethod.Get, adres, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<SeoPregledTyalo>()
            ?? throw new InvalidOperationException("Прегледът не върна тяло.");
    }

    private static async Task<Scena> ProduktAsync(
        HttpClient klient,
        string token,
        string prefiks,
        string? metaZaglavie = null)
    {
        var kategoriya = await SazdayAsync<KategoriyaDetailTyalo>(
            klient, token, "/api/categories",
            new { name = $"Категория {prefiks}", slug = $"{prefiks}-kategoriya" });

        var marka = await SazdayAsync<MarkaDetailTyalo>(
            klient, token, "/api/brands",
            new { name = $"Марка {prefiks}", slug = $"{prefiks}-marka" });

        var ime = $"Продукт {prefiks}";

        var produkt = await SazdayAsync<ProduktDetailTyalo>(
            klient, token, "/api/products",
            new
            {
                name = ime,
                slug = $"{prefiks}-produkt",
                kind = "Instrument",
                categoryId = kategoriya.Id,
                brandId = marka.Id,
                metaTitle = metaZaglavie,
                shortDescription = "Писалка със златно перо.",
                description = "<p>Описание за този магазин.</p>",
                price = 749.00m,
                stock = 2,
            });

        return new Scena(produkt.Id, ime);
    }

    private static async Task<T> SazdayAsync<T>(
        HttpClient klient,
        string token,
        string pat,
        object telo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(HttpMethod.Post, pat, telo, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<T>()
            ?? throw new InvalidOperationException($"{pat} не върна тяло.");
    }
}
