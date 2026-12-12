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
/// Картата на сайта (Етап 6.3). Проверява ПРАВИЛОТО кое влиза в картата, а не
/// как се публикува продукт: състоянието се нарежда направо в базата, защото
/// условията за публикуване си имат свои тестове.
/// </summary>
[Collection(ApiCollection.Ime)]
public class SitemapTests
{
    private readonly PeroApiFactory _fabrika;

    public SitemapTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Indeksat_sochi_kam_chastite()
    {
        var (klient, token) = await AdminAsync();
        var produkt = await ProduktAsync(klient, token, "sm1", publikuvan: true);

        var (kod, vid, xml) = await VzemiAsync(klient, "/sitemap.xml");

        Assert.Equal(HttpStatusCode.OK, kod);
        Assert.Equal("application/xml", vid);
        Assert.Contains("<sitemapindex", xml);
        Assert.Contains("/sitemap-stranici.xml", xml);
        Assert.Contains("/sitemap-produkti.xml", xml);
        Assert.Contains("/sitemap-kategorii.xml", xml);

        // Индексът сочи към части, не към адреси на страници.
        Assert.DoesNotContain(produkt.Slug, xml);
    }

    [Fact]
    public async Task Publikuvaniyat_produkt_vliza_chernovata_ne()
    {
        var (klient, token) = await AdminAsync();
        var publikuvan = await ProduktAsync(klient, token, "sm2", publikuvan: true);
        var chernova = await ProduktAsync(klient, token, "sm3", publikuvan: false);

        var (_, _, xml) = await VzemiAsync(klient, "/sitemap-produkti.xml");

        // Чернова в картата е обещание, което страницата после не изпълнява.
        Assert.Contains(PublicPaths.Product(publikuvan.Slug), xml);
        Assert.DoesNotContain(PublicPaths.Product(chernova.Slug), xml);
    }

    [Fact]
    public async Task Neaktivnata_kategoriya_ne_vliza()
    {
        var (klient, token) = await AdminAsync();

        var aktivna = await SazdayAsync<KategoriyaDetailTyalo>(
            klient, token, "/api/categories",
            new { name = "Категория sm4", slug = "sm4-aktivna" });

        var skrita = await SazdayAsync<KategoriyaDetailTyalo>(
            klient, token, "/api/categories",
            new { name = "Категория sm5", slug = "sm5-skrita", isActive = false });

        var (_, _, xml) = await VzemiAsync(klient, "/sitemap-kategorii.xml");

        Assert.Contains(PublicPaths.Category(aktivna.Slug), xml);
        Assert.DoesNotContain(PublicPaths.Category(skrita.Slug), xml);
    }

    [Fact]
    public async Task Svoboden_etiket_nyama_adres_i_ne_vliza()
    {
        var (klient, token) = await AdminAsync();

        var povod = await SazdayAsync<TagDetailTyalo>(
            klient, token, "/api/tags",
            new { kind = "Occasion", name = "Повод sm6", slug = "sm6-povod" });

        var svoboden = await SazdayAsync<TagDetailTyalo>(
            klient, token, "/api/tags",
            new { kind = "Free", name = "Етикет sm7", slug = "sm7-svoboden" });

        var (_, _, xml) = await VzemiAsync(klient, "/sitemap-etiketi.xml");

        Assert.Contains($"/podaraci/povod/{povod.Slug}", xml);
        Assert.DoesNotContain(svoboden.Slug, xml);
    }

    [Fact]
    public async Task Seriya_na_skrita_marka_ne_vliza()
    {
        var (klient, token) = await AdminAsync();

        var marka = await SazdayAsync<MarkaDetailTyalo>(
            klient, token, "/api/brands",
            new { name = "Марка sm8", slug = "sm8-marka" });

        var seriya = await SazdayAsync<SeriyaDetailTyalo>(
            klient, token, $"/api/brands/{marka.Id}/series",
            new { name = "Серия sm8", slug = "sm8-seriya" });

        var (_, _, predi) = await VzemiAsync(klient, "/sitemap-serii.xml");

        Assert.Contains(PublicPaths.Series(marka.Slug, seriya.Slug), predi);

        using var skriy = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/brands/{marka.Id}",
            new { name = marka.Name, slug = marka.Slug, isActive = false },
            token);

        using var otgovor = await klient.SendAsync(skriy);

        otgovor.EnsureSuccessStatusCode();

        var (_, _, sled) = await VzemiAsync(klient, "/sitemap-serii.xml");

        // Адресът на серията съдържа адреса на марката: скрита марка значи,
        // че страницата на серията не се сервира.
        Assert.DoesNotContain(PublicPaths.Series(marka.Slug, seriya.Slug), sled);
    }

    [Fact]
    public async Task Stranicite_sadarzhat_samo_nachalnata()
    {
        var klient = await _fabrika.KlientAsync();

        var (kod, _, xml) = await VzemiAsync(klient, "/sitemap-stranici.xml");

        Assert.Equal(HttpStatusCode.OK, kod);
        Assert.Single(Mesta(xml, "<url>"));
        Assert.Contains("/</loc>", xml);

        // Дата, която не знаем, е по-лоша от липсваща.
        Assert.DoesNotContain("lastmod", xml);
    }

    [Fact]
    public async Task Nepoznata_chast_e_404()
    {
        var klient = await _fabrika.KlientAsync();

        var (kod, _, _) = await VzemiAsync(klient, "/sitemap-statii.xml");

        // Празна карта би казала на търсачката, че тези адреси ги няма.
        Assert.Equal(HttpStatusCode.NotFound, kod);
    }

    [Fact]
    public async Task Kanonichniyat_proizhod_bie_adresa_na_zayavkata()
    {
        var klient = await _fabrika.KlientAsync();

        try
        {
            await NastroykaAsync(SeoSettingKeys.KanonichenProizhod, "https://pero.bg");

            var (_, _, xml) = await VzemiAsync(klient, "/sitemap.xml");

            // Зад посредник без `X-Forwarded-Proto` заявката лъже за схемата;
            // настройката е онова, което пази картата от „http“ в индекса.
            Assert.Contains("https://pero.bg/sitemap-", xml);
            Assert.DoesNotContain("localhost", xml);
        }
        finally
        {
            await NastroykaAsync(SeoSettingKeys.KanonichenProizhod, null);
        }
    }

    // --- Помощници ------------------------------------------------------

    private sealed record Produkt(Guid Id, string Slug);

    private static IEnumerable<int> Mesta(string tyalo, string koeto)
    {
        var nomer = tyalo.IndexOf(koeto, StringComparison.Ordinal);

        while (nomer >= 0)
        {
            yield return nomer;

            nomer = tyalo.IndexOf(koeto, nomer + koeto.Length, StringComparison.Ordinal);
        }
    }

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static async Task<(HttpStatusCode Kod, string? Vid, string Tyalo)> VzemiAsync(
        HttpClient klient,
        string pat)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(HttpMethod.Get, pat);

        using var otgovor = await klient.SendAsync(zayavka);

        return (
            otgovor.StatusCode,
            otgovor.Content.Headers.ContentType?.MediaType,
            await otgovor.Content.ReadAsStringAsync());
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

    private async Task<Produkt> ProduktAsync(
        HttpClient klient,
        string token,
        string prefiks,
        bool publikuvan)
    {
        var kategoriya = await SazdayAsync<KategoriyaDetailTyalo>(
            klient, token, "/api/categories",
            new { name = $"Категория {prefiks}", slug = $"{prefiks}-kategoriya" });

        var marka = await SazdayAsync<MarkaDetailTyalo>(
            klient, token, "/api/brands",
            new { name = $"Марка {prefiks}", slug = $"{prefiks}-marka" });

        var produkt = await SazdayAsync<ProduktDetailTyalo>(
            klient, token, "/api/products",
            new
            {
                name = $"Продукт {prefiks}",
                slug = $"{prefiks}-produkt",
                kind = "Instrument",
                categoryId = kategoriya.Id,
                brandId = marka.Id,
                price = 199.00m,
                stock = 3,
            });

        if (publikuvan)
        {
            // Състоянието се нарежда направо: условията за публикуване (снимка,
            // артикулен номер, GPSR полетата) имат свои тестове, а тук се
            // проверява кое влиза в картата.
            await _fabrika.SObhvatAsync(async dostavchik =>
            {
                var baza = dostavchik.GetRequiredService<PeroDbContext>();

                var red = await baza.Products.FirstAsync(zapis => zapis.Id == produkt.Id);

                red.Status = ProductStatus.Published;

                await baza.SaveChangesAsync();
            });
        }

        return new Produkt(produkt.Id, produkt.Slug);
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
