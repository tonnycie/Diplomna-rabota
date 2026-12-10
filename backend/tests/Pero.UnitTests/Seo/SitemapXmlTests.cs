using Pero.Domain.Seo;

namespace Pero.UnitTests.Seo;

public class SitemapXmlTests
{
    private static readonly DateTimeOffset Moment =
        new(2026, 12, 10, 14, 30, 0, TimeSpan.FromHours(2));

    [Fact]
    public void Urlset_sglobyava_palen_adres()
    {
        var xml = SitemapXml.Urlset("https://pero.bg", [new SitemapEntry("/produkt/parker-51", null)]);

        Assert.Contains("<loc>https://pero.bg/produkt/parker-51</loc>", xml);
    }

    [Fact]
    public void Proizhod_s_naklonena_cherta_ne_udvoyava_razdelitelya()
    {
        var xml = SitemapXml.Urlset("https://pero.bg/", [new SitemapEntry("/marka/parker", null)]);

        Assert.Contains("https://pero.bg/marka/parker", xml);
        Assert.DoesNotContain("pero.bg//", xml);
    }

    [Fact]
    public void Nachalnata_stranica_ostava_edna_cherta()
    {
        var xml = SitemapXml.Urlset("https://pero.bg", [new SitemapEntry("/", null)]);

        Assert.Contains("<loc>https://pero.bg/</loc>", xml);
    }

    [Fact]
    public void Lastmod_e_po_W3C_i_ne_zavisi_ot_kulturata()
    {
        var predi = Thread.CurrentThread.CurrentCulture;

        try
        {
            // Машината на магазина е с българска подредба (Р: решението да не
            // се изключва глобализацията), а датата в картата е по протокол.
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("bg-BG");

            var xml = SitemapXml.Urlset("https://pero.bg", [new SitemapEntry("/", Moment)]);

            Assert.Contains("<lastmod>2026-12-10T14:30:00+02:00</lastmod>", xml);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = predi;
        }
    }

    [Fact]
    public void Bez_lastmod_redat_go_nyama()
    {
        var xml = SitemapXml.Urlset("https://pero.bg", [new SitemapEntry("/", null)]);

        Assert.DoesNotContain("lastmod", xml);
    }

    [Fact]
    public void Kirilski_slug_se_kodira()
    {
        // Slug-овете са транслитерирани, но картата не бива да зависи от това:
        // един кирилски адрес в XML без кодиране е невалиден файл.
        var xml = SitemapXml.Urlset("https://pero.bg", [new SitemapEntry("/marka/перо", null)]);

        Assert.Contains("/marka/%D0%BF%D0%B5%D1%80%D0%BE", xml);
    }

    [Fact]
    public void Naklonenite_cherti_v_pata_ostavat_razdeliteli()
    {
        var xml = SitemapXml.Urlset(
            "https://pero.bg", [new SitemapEntry(PublicPaths.Series("parker", "sonnet"), null)]);

        Assert.Contains("<loc>https://pero.bg/marka/parker/sonnet</loc>", xml);
        Assert.DoesNotContain("%2F", xml);
    }

    [Fact]
    public void Prazna_karta_e_validen_urlset()
    {
        var xml = SitemapXml.Urlset("https://pero.bg", []);

        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>", xml);
        Assert.Contains("<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">", xml);
        Assert.EndsWith("</urlset>", xml);
        Assert.DoesNotContain("<url>", xml);
    }

    [Fact]
    public void Indeksat_sochi_kam_chastite()
    {
        var xml = SitemapXml.Index("https://pero.bg", [
            new SitemapEntry(SitemapSections.Pat(SitemapSections.Products), Moment),
            new SitemapEntry(SitemapSections.Pat(SitemapSections.Brands), null),
        ]);

        Assert.Contains("<sitemapindex", xml);
        Assert.Contains("<loc>https://pero.bg/sitemap-produkti.xml</loc>", xml);
        Assert.Contains("<loc>https://pero.bg/sitemap-marki.xml</loc>", xml);
        Assert.Contains("<lastmod>2026-12-10T14:30:00+02:00</lastmod>", xml);
        Assert.EndsWith("</sitemapindex>", xml);
    }

    [Fact]
    public void Poznata_razlichava_chastite()
    {
        Assert.True(SitemapSections.Poznata("produkti"));
        Assert.False(SitemapSections.Poznata("Produkti"));
        Assert.False(SitemapSections.Poznata("statii"));
        Assert.Equal(6, SitemapSections.All.Length);
    }
}
