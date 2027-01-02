using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Catalog;
using Pero.Domain.Seo;
using Pero.Domain.Settings;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Seo;

/// <summary>
/// Главата на страниците на витрината (Етап 6.4): заглавие от шаблон,
/// каноничен адрес от маршрута, `meta robots` от състоянието, трохи и
/// разметка.
/// </summary>
[Collection(ApiCollection.Ime)]
public class SeoPagesTests
{
    private readonly PeroApiFactory _fabrika;

    public SeoPagesTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Produkt_bez_meta_zaglavie_vzima_ot_shablona()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ProduktAsync(klient, token, "sp1", publikuvan: true);

        var (kod, html) = await VzemiAsync(klient, PublicPaths.Product(scena.Slug));

        Assert.Equal(HttpStatusCode.OK, kod);

        var zaglavie = Mezhdu(html, "<title>", "</title>");

        // Шаблонът по подразбиране е „{{name}} - {{brand}} | {{site}}“:
        // двеста продукта не получават мета заглавия на ръка.
        Assert.Contains(scena.Ime, zaglavie);
        Assert.Contains(scena.Marka, zaglavie);
    }

    [Fact]
    public async Task Svoeto_meta_zaglavie_bie_shablona()
    {
        var (klient, token) = await AdminAsync();
        var scena = await ProduktAsync(
            klient, token, "sp2", publikuvan: true, metaZaglavie: "Своето заглавие sp2");

        var (_, html) = await VzemiAsync(klient, PublicPaths.Product(scena.Slug));

        Assert.Equal("Своето заглавие sp2", Mezhdu(html, "<title>", "</title>"));
    }

    [Fact]
    public async Task Publikuvaniyat_produkt_se_indeksira_chernovata_ne()
    {
        var (klient, token) = await AdminAsync();
        var publikuvan = await ProduktAsync(klient, token, "sp3", publikuvan: true);
        var chernova = await ProduktAsync(klient, token, "sp4", publikuvan: false);

        var (_, prvi) = await VzemiAsync(klient, PublicPaths.Product(publikuvan.Slug));
        var (vtoriKod, vtori) = await VzemiAsync(klient, PublicPaths.Product(chernova.Slug));

        Assert.Equal(MetaRobots.IndexFollow, Robots(prvi));

        // Черновата НЕ е 404: адресът ѝ дава страница с noindex, за да може
        // човекът да я види, преди да публикува.
        Assert.Equal(HttpStatusCode.OK, vtoriKod);
        Assert.Equal(MetaRobots.NoIndexNoFollow, Robots(vtori));
    }

    [Fact]
    public async Task Filtriranata_kategoriya_e_noindex_follow_s_kanonichen_bez_parametri()
    {
        var (klient, token) = await AdminAsync();

        var kategoriya = await SazdayAsync<KategoriyaDetailTyalo>(
            klient, token, "/api/categories",
            new { name = "Категория sp5", slug = "sp5-kategoriya" });

        var pat = PublicPaths.Category(kategoriya.Slug);

        var (_, html) = await VzemiAsync(klient, $"{pat}?cvyat=cheren&cena=do-100");

        // Google, насока за фасетна навигация: филтрираните варианти не бива
        // да се индексират, но връзките по тях се следват.
        Assert.Equal(MetaRobots.NoIndexFollow, Robots(html));
        Assert.EndsWith(pat, Kanonichen(html));
        Assert.DoesNotContain("cvyat", Kanonichen(html));
    }

    [Fact]
    public async Task Stranica_dve_ima_svoy_kanonichen_adres()
    {
        var (klient, token) = await AdminAsync();

        var kategoriya = await SazdayAsync<KategoriyaDetailTyalo>(
            klient, token, "/api/categories",
            new { name = "Категория sp6", slug = "sp6-kategoriya" });

        var pat = PublicPaths.Category(kategoriya.Slug);

        var (_, html) = await VzemiAsync(klient, $"{pat}?page=2");

        // Най-честата грешка при странирането: каноничният адрес на всяка
        // страница сочи към първата. Тук страница 2 е свой адрес.
        Assert.EndsWith($"{pat}?page=2", Kanonichen(html));
        Assert.Equal(MetaRobots.IndexFollow, Robots(html));
    }

    [Fact]
    public async Task Stranica_edno_e_bez_parametar()
    {
        var (klient, token) = await AdminAsync();

        var kategoriya = await SazdayAsync<KategoriyaDetailTyalo>(
            klient, token, "/api/categories",
            new { name = "Категория sp7", slug = "sp7-kategoriya" });

        var pat = PublicPaths.Category(kategoriya.Slug);

        var (_, html) = await VzemiAsync(klient, $"{pat}?page=1");

        Assert.EndsWith(pat, Kanonichen(html));
    }

    [Fact]
    public async Task Nepoznat_adres_e_404()
    {
        var klient = await _fabrika.KlientAsync();

        var (produkt, _) = await VzemiAsync(klient, "/produkt/nyama-takav-produkt");
        var (kategoriya, _) = await VzemiAsync(klient, "/kategoriya/nyama-takava");
        var (tag, _) = await VzemiAsync(klient, "/podaraci/nepoznat-vid/koleda");

        Assert.Equal(HttpStatusCode.NotFound, produkt);
        Assert.Equal(HttpStatusCode.NotFound, kategoriya);

        // Непознат отрезък значи, че страницата я няма, а не че тагът е друг.
        Assert.Equal(HttpStatusCode.NotFound, tag);
    }

    [Fact]
    public async Task Produkt_v_podkategoriya_nosi_trohi()
    {
        var (klient, token) = await AdminAsync();

        var roditel = await SazdayAsync<KategoriyaDetailTyalo>(
            klient, token, "/api/categories",
            new { name = "Писалки sp8", slug = "sp8-pisalki" });

        var dete = await SazdayAsync<KategoriyaDetailTyalo>(
            klient, token, "/api/categories",
            new { parentId = roditel.Id, name = "Писалки с перо sp8", slug = "sp8-s-pero" });

        var marka = await SazdayAsync<MarkaDetailTyalo>(
            klient, token, "/api/brands",
            new { name = "Марка sp8", slug = "sp8-marka" });

        var produkt = await SazdayAsync<ProduktDetailTyalo>(
            klient, token, "/api/products",
            new
            {
                name = "Продукт sp8",
                slug = "sp8-produkt",
                kind = "Instrument",
                categoryId = dete.Id,
                brandId = marka.Id,
                price = 299.00m,
                stock = 1,
            });

        var (_, html) = await VzemiAsync(klient, PublicPaths.Product(produkt.Slug));

        // Трите трохи: родителят, подкатегорията и продуктът. Едните за
        // човека, другите за търсачката, и двете от маршрута.
        Assert.Contains("BreadcrumbList", html);
        Assert.Contains("\"position\":3", html);
        Assert.Contains(PublicPaths.Category(roditel.Slug), html);
        Assert.Contains("aria-label", html);
    }

    [Fact]
    public async Task Nachalnata_stranica_e_bez_trohi()
    {
        var klient = await _fabrika.KlientAsync();

        var (kod, html) = await VzemiAsync(klient, "/");

        Assert.Equal(HttpStatusCode.OK, kod);

        // BreadcrumbList с един елемент не казва нищо.
        Assert.DoesNotContain("BreadcrumbList", html);
        Assert.Equal(MetaRobots.IndexFollow, Robots(html));
    }

    [Fact]
    public async Task Razmetkata_e_organizaciya_i_sayt_bez_SearchAction()
    {
        var klient = await _fabrika.KlientAsync();

        var (_, html) = await VzemiAsync(klient, "/");

        Assert.Contains("\"Organization\"", html);
        Assert.Contains("\"OnlineStore\"", html);
        Assert.Contains("\"WebSite\"", html);
        Assert.Contains("#organization", html);

        // Google премахна документацията и архивира nositelinkssearchbox на
        // 29 ноември 2024 г. Разметка за несъществуваща функция е работа,
        // която не връща нищо.
        Assert.DoesNotContain("SearchAction", html);
    }

    [Fact]
    public async Task Robots_txt_idva_ot_nastroykite()
    {
        var klient = await _fabrika.KlientAsync();

        try
        {
            await NastroykaAsync(SeoSettingKeys.Robots, "User-agent: *\nDisallow: /proba/");

            var (kod, tekst) = await VzemiAsync(klient, "/robots.txt");

            Assert.Equal(HttpStatusCode.OK, kod);
            Assert.Contains("Disallow: /proba/", tekst);

            // Редът с картата се добавя при рендирането: човек, който
            // пренапише файла, не бива да може да я скрие, без да иска.
            Assert.Contains("Sitemap: ", tekst);
            Assert.Contains("/sitemap.xml", tekst);
        }
        finally
        {
            await NastroykaAsync(SeoSettingKeys.Robots, null);
        }
    }

    [Fact]
    public async Task Robots_txt_bez_nastroyka_e_bezopasnoto_podrazbirane()
    {
        var klient = await _fabrika.KlientAsync();

        var (_, tekst) = await VzemiAsync(klient, "/robots.txt");

        Assert.Contains("Disallow: /api/", tekst);
        Assert.DoesNotContain("Disallow: /\n", tekst);
    }

    [Fact]
    public async Task Seriya_na_skrita_marka_e_noindex()
    {
        var (klient, token) = await AdminAsync();

        var marka = await SazdayAsync<MarkaDetailTyalo>(
            klient, token, "/api/brands",
            new { name = "Марка sp9", slug = "sp9-marka" });

        var seriya = await SazdayAsync<SeriyaDetailTyalo>(
            klient, token, $"/api/brands/{marka.Id}/series",
            new { name = "Серия sp9", slug = "sp9-seriya" });

        var pat = PublicPaths.Series(marka.Slug, seriya.Slug);

        var (_, predi) = await VzemiAsync(klient, pat);

        Assert.Equal(MetaRobots.IndexFollow, Robots(predi));

        using var skriy = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/brands/{marka.Id}",
            new { name = marka.Name, slug = marka.Slug, isActive = false },
            token);

        using var otgovor = await klient.SendAsync(skriy);

        otgovor.EnsureSuccessStatusCode();

        var (kod, sled) = await VzemiAsync(klient, pat);

        // Адресът на серията минава през марката: скрита марка значи, че
        // страницата ѝ не бива да се индексира.
        Assert.Equal(HttpStatusCode.OK, kod);
        Assert.Equal(MetaRobots.NoIndexNoFollow, Robots(sled));
    }

    // Блогът (задача „Блог“, 5.2): заглушката е сменена нарочно с истинските
    // страници — единственият стар тест, който заданието позволява да се пипне.

    [Fact]
    public async Task Publikuvanata_statiya_e_200_i_se_indeksira()
    {
        var (klient, token) = await BlogPomoshtnitsi.RedaktorAsync(_fabrika);
        var statiya = await BlogPomoshtnitsi.SazdayAsync(klient, token, "Статия sp " + BlogPomoshtnitsi.Duma(), publikuvay: true);

        var (kod, html) = await VzemiAsync(klient, PublicPaths.BlogPost(statiya.Slug));

        Assert.Equal(HttpStatusCode.OK, kod);
        Assert.Equal(MetaRobots.IndexFollow, Robots(html));
        Assert.Contains(statiya.Title, Mezhdu(html, "<title>", "</title>"));
        Assert.EndsWith(PublicPaths.BlogPost(statiya.Slug), Kanonichen(html));
    }

    [Fact]
    public async Task Chernovata_statiya_se_otvarya_s_noindex()
    {
        var (klient, token) = await BlogPomoshtnitsi.RedaktorAsync(_fabrika);
        var statiya = await BlogPomoshtnitsi.SazdayAsync(klient, token, "Чернова sp " + BlogPomoshtnitsi.Duma());

        var (kod, html) = await VzemiAsync(klient, PublicPaths.BlogPost(statiya.Slug));

        Assert.Equal(HttpStatusCode.OK, kod);
        Assert.Equal(MetaRobots.NoIndexNoFollow, Robots(html));
    }

    [Fact]
    public async Task Nepoznata_statiya_e_404()
    {
        var klient = await _fabrika.KlientAsync();

        var (kod, _) = await VzemiAsync(klient, PublicPaths.BlogPost("nyama-takava-" + BlogPomoshtnitsi.Duma()));

        Assert.Equal(HttpStatusCode.NotFound, kod);
    }

    [Fact]
    public async Task Svalenata_statiya_e_410_s_noindex()
    {
        var (klient, token) = await BlogPomoshtnitsi.RedaktorAsync(_fabrika);
        var statiya = await BlogPomoshtnitsi.SazdayAsync(klient, token, "Свалена sp " + BlogPomoshtnitsi.Duma(), publikuvay: true);

        await BlogPomoshtnitsi.StatusAsync(klient, token, statiya.Id, "PendingReview");

        var (kod, html) = await VzemiAsync(klient, PublicPaths.BlogPost(statiya.Slug));

        Assert.Equal(HttpStatusCode.Gone, kod);
        Assert.Equal(MetaRobots.NoIndexFollow, Robots(html));
    }

    [Fact]
    public async Task Blogat_e_s_glava_a_filtriraniyat_s_noindex()
    {
        var klient = await _fabrika.KlientAsync();

        var (kod, html) = await VzemiAsync(klient, PublicPaths.Blog);
        var (_, filtriran) = await VzemiAsync(klient, "/blog?search=" + BlogPomoshtnitsi.Duma());
        var (_, vtora) = await VzemiAsync(klient, "/blog?page=2");

        Assert.Equal(HttpStatusCode.OK, kod);
        Assert.StartsWith("Блог — ", WebUtility.HtmlDecode(Mezhdu(html, "<title>", "</title>")));
        Assert.Equal(MetaRobots.IndexFollow, Robots(html));
        Assert.Equal(MetaRobots.NoIndexFollow, Robots(filtriran));
        Assert.EndsWith("/blog?page=2", Kanonichen(vtora));
    }

    [Fact]
    public async Task Adresat_za_spodelyane_e_ot_kanonichniya_proizhod()
    {
        var (klient, token) = await BlogPomoshtnitsi.RedaktorAsync(_fabrika);
        var statiya = await BlogPomoshtnitsi.SazdayAsync(klient, token, "Споделяне sp " + BlogPomoshtnitsi.Duma(), publikuvay: true);

        try
        {
            await NastroykaAsync(SeoSettingKeys.KanonichenProizhod, "https://pero.bg");

            var (_, html) = await VzemiAsync(klient, PublicPaths.BlogPost(statiya.Slug));

            // Не от заглавката `Host` на заявката: подменен хост не влиза в страницата.
            Assert.Contains("sharer.php?u=" + Uri.EscapeDataString("https://pero.bg" + PublicPaths.BlogPost(statiya.Slug)), html);
            Assert.DoesNotContain(Uri.EscapeDataString("http://localhost"), html);
        }
        finally
        {
            await NastroykaAsync(SeoSettingKeys.KanonichenProizhod, null);
        }
    }

    [Fact]
    public async Task Pod_chernovata_nyama_pokana_za_komentar()
    {
        var (klient, token) = await BlogPomoshtnitsi.RedaktorAsync(_fabrika);
        var statiya = await BlogPomoshtnitsi.SazdayAsync(klient, token, "Чернова без коментари sp " + BlogPomoshtnitsi.Duma());

        var (kod, html) = await VzemiAsync(klient, PublicPaths.BlogPost(statiya.Slug));

        // Черновата се отваря за преглед (5.2), но под нея никой не пише (6.1).
        Assert.Equal(HttpStatusCode.OK, kod);
        Assert.DoesNotContain("id=\"komentari\"", html);
        Assert.DoesNotContain("Задай първия въпрос", WebUtility.HtmlDecode(html));
    }

    [Fact]
    public async Task Filtrite_na_bloga_rabotyat_zaedno()
    {
        var (klient, token) = await BlogPomoshtnitsi.RedaktorAsync(_fabrika);
        var duma = BlogPomoshtnitsi.Duma();
        var kategoriya = await BlogPomoshtnitsi.KategoriyaAsync(klient, token, "Филтри " + duma);
        var etiket = await BlogPomoshtnitsi.EtiketAsync(klient, token, "Етикет " + duma);

        await BlogPomoshtnitsi.SazdayAsync(
            klient, token, "Филтри sp " + duma, publikuvay: true, kategorii: [kategoriya.Id], etiketi: [etiket.Id]);

        var (_, html) = await VzemiAsync(klient, $"/blog?search={duma}&etiket={etiket.Slug}&pageSize=24");
        var tekst = WebUtility.HtmlDecode(html);

        // Категорията пази търсенето, етикета и броя (5.3) и почва от първа страница.
        Assert.Contains(
            $"href=\"/blog?search={duma}&kategoriya={kategoriya.Slug}&etiket={etiket.Slug}&pageSize=24\"",
            tekst);

        // Търсенето пази етикета и броя.
        Assert.Contains($"<input type=\"hidden\" name=\"etiket\" value=\"{etiket.Slug}\" />", tekst);
        Assert.Contains("<input type=\"hidden\" name=\"pageSize\" value=\"24\" />", tekst);
    }

    // --- Помощници ------------------------------------------------------

    private sealed record Scena(Guid Id, string Slug, string Ime, string Marka);

    private static string Robots(string html) =>
        Mezhdu(html, "<meta name=\"robots\" content=\"", "\"");

    private static string Kanonichen(string html) =>
        Mezhdu(html, "<link rel=\"canonical\" href=\"", "\"");

    private static string Mezhdu(string tyalo, string ot, string dokade)
    {
        var nachalo = tyalo.IndexOf(ot, StringComparison.Ordinal);

        Assert.True(nachalo >= 0, $"Няма „{ot}“ в отговора.");

        nachalo += ot.Length;

        var kray = tyalo.IndexOf(dokade, nachalo, StringComparison.Ordinal);

        Assert.True(kray > nachalo, $"Няма край „{dokade}“ след „{ot}“.");

        return tyalo[nachalo..kray];
    }

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static async Task<(HttpStatusCode Kod, string Tyalo)> VzemiAsync(
        HttpClient klient,
        string pat)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(HttpMethod.Get, pat);

        using var otgovor = await klient.SendAsync(zayavka);

        return (otgovor.StatusCode, await otgovor.Content.ReadAsStringAsync());
    }

    private async Task NastroykaAsync(string klyuch, string? stoynost)
    {
        await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var red = await baza.SiteSettings
                .FirstOrDefaultAsync(nastroyka => nastroyka.Key == klyuch);

            if (stoynost is null)
            {
                if (red is not null)
                {
                    baza.SiteSettings.Remove(red);
                }
            }
            else if (red is null)
            {
                baza.SiteSettings.Add(new SiteSetting { Key = klyuch, Value = stoynost });
            }
            else
            {
                red.Value = stoynost;
            }

            await baza.SaveChangesAsync();
        });
    }

    private async Task<Scena> ProduktAsync(
        HttpClient klient,
        string token,
        string prefiks,
        bool publikuvan,
        string? metaZaglavie = null)
    {
        var kategoriya = await SazdayAsync<KategoriyaDetailTyalo>(
            klient, token, "/api/categories",
            new { name = $"Категория {prefiks}", slug = $"{prefiks}-kategoriya" });

        var imeNaMarka = $"Марка {prefiks}";

        var marka = await SazdayAsync<MarkaDetailTyalo>(
            klient, token, "/api/brands",
            new { name = imeNaMarka, slug = $"{prefiks}-marka" });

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
                price = 249.00m,
                stock = 2,
            });

        if (publikuvan)
        {
            await _fabrika.SObhvatAsync(async dostavchik =>
            {
                var baza = dostavchik.GetRequiredService<PeroDbContext>();

                var red = await baza.Products.FirstAsync(zapis => zapis.Id == produkt.Id);

                red.Status = ProductStatus.Published;

                await baza.SaveChangesAsync();
            });
        }

        return new Scena(produkt.Id, produkt.Slug, ime, imeNaMarka);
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
