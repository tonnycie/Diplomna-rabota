using System.Xml.Linq;
using Pero.Domain.Feeds;

namespace Pero.UnitTests.Feeds;

/// <summary>
/// Писачите на фидове: валиден RSS 2.0 с `g:` пространството, диалектните
/// разлики (Meta пише availability с интервал, TikTok казва sku_id) и
/// правилото за идентификаторите.
/// </summary>
public class FeedWritersTests
{
    private static readonly XNamespace G = "http://base.google.com/ns/1.0";

    private static FeedItem Red(
        bool inStock = true,
        decimal? salePrice = null,
        string? brand = "Марка",
        string? gtin = "3800000000011") => new(
        Id: "SKU-1",
        Title: "Писалка Атлас - Черен",
        Description: "Описание с <таг> и &амперсанд.",
        Link: "http://localhost:5173/produkt/pisalka",
        ImageLink: "http://localhost:5173/media/11111111-1111-1111-1111-111111111111/zoom",
        AdditionalImageLinks: ["http://localhost:5173/media/2/zoom"],
        Price: 110m,
        SalePrice: salePrice,
        SalePriceEffectiveDate: salePrice is null ? null : "2026-06-01T00:00+03:00/2026-06-30T23:59+03:00",
        InStock: inStock,
        Brand: brand,
        Gtin: gtin,
        Mpn: null,
        ItemGroupId: "42",
        ProductType: "Пишещи > Писалки",
        GoogleProductCategory: "Office Supplies",
        ShippingWeightKg: 0.015m);

    private static XDocument Xml(FeedDialect dialekt, params FeedItem[] redove) =>
        XDocument.Parse(FeedXmlWriter.Sglobi(
            "Перо", "http://localhost:5173", dialekt, redove, FeedPolja.PoPodrazbirane));

    [Fact]
    public void XML_e_validen_RSS_s_g_prostranstvoto()
    {
        var xml = Xml(FeedDialect.Google, Red());

        Assert.Equal("rss", xml.Root!.Name.LocalName);
        Assert.Equal("2.0", xml.Root.Attribute("version")!.Value);

        var item = xml.Descendants("item").Single();

        Assert.Equal("SKU-1", item.Element(G + "id")!.Value);
        Assert.Equal("110.00 EUR", item.Element(G + "price")!.Value);
        Assert.Equal("new", item.Element(G + "condition")!.Value);
        Assert.Equal("42", item.Element(G + "item_group_id")!.Value);
        Assert.Equal("Office Supplies", item.Element(G + "google_product_category")!.Value);
        Assert.Equal("0.015 kg", item.Element(G + "shipping_weight")!.Value);

        // Описанието е екранирано и пак се чете същото.
        Assert.Equal("Описание с <таг> и &амперсанд.", item.Element(G + "description")!.Value);
    }

    [Fact]
    public void Google_pishe_in_stock_s_dolna_cherta_a_Meta_s_interval()
    {
        var google = Xml(FeedDialect.Google, Red()).Descendants(G + "availability").Single();
        var meta = Xml(FeedDialect.Meta, Red()).Descendants(G + "availability").Single();

        Assert.Equal("in_stock", google.Value);
        Assert.Equal("in stock", meta.Value);
    }

    [Fact]
    public void Izcherpaniyat_e_out_of_stock()
    {
        var google = Xml(FeedDialect.Google, Red(inStock: false))
            .Descendants(G + "availability").Single();

        Assert.Equal("out_of_stock", google.Value);
    }

    [Fact]
    public void TikTok_imenuva_identifikatora_sku_id()
    {
        var xml = Xml(FeedDialect.TikTok, Red());

        Assert.Single(xml.Descendants(G + "sku_id"));
        Assert.Empty(xml.Descendants(G + "id"));
    }

    [Fact]
    public void Bez_identifikatori_vliza_identifier_exists_no()
    {
        var bez = Xml(FeedDialect.Google, Red(brand: null, gtin: null));

        Assert.Equal("no", bez.Descendants(G + "identifier_exists").Single().Value);

        var sIdentifikatori = Xml(FeedDialect.Google, Red());

        Assert.Empty(sIdentifikatori.Descendants(G + "identifier_exists"));
    }

    [Fact]
    public void Promocionalnata_cena_nosi_i_perioda_si()
    {
        var item = Xml(FeedDialect.Google, Red(salePrice: 80m)).Descendants("item").Single();

        Assert.Equal("80.00 EUR", item.Element(G + "sale_price")!.Value);
        Assert.Contains("/", item.Element(G + "sale_price_effective_date")!.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Izklyucheno_pole_ne_se_pishe()
    {
        var polja = new HashSet<string>(StringComparer.Ordinal) { "brand" };

        var xml = XDocument.Parse(FeedXmlWriter.Sglobi(
            "Перо", "http://localhost:5173", FeedDialect.Google, [Red()], polja));

        var item = xml.Descendants("item").Single();

        Assert.NotNull(item.Element(G + "brand"));
        Assert.Null(item.Element(G + "shipping_weight"));
        Assert.Null(item.Element(G + "product_type"));
    }

    [Fact]
    public void TSV_nosi_zaglaviyata_na_dialekta()
    {
        var google = FeedTsvWriter.Sglobi(FeedDialect.Google, [Red()], FeedPolja.PoPodrazbirane);
        var tiktok = FeedTsvWriter.Sglobi(FeedDialect.TikTok, [Red()], FeedPolja.PoPodrazbirane);

        Assert.StartsWith("id\ttitle\t", google, StringComparison.Ordinal);
        Assert.StartsWith("sku_id\ttitle\t", tiktok, StringComparison.Ordinal);
        Assert.Contains("110.00 EUR", google, StringComparison.Ordinal);
        Assert.Contains("in stock", tiktok, StringComparison.Ordinal);
    }
}

/// <summary>Тайният ключ на фида.</summary>
public class FeedTokenTests
{
    [Fact]
    public void Tokenat_e_dalag_URL_bezopasen_i_vseki_pat_razlichen()
    {
        var parvi = FeedToken.Nov();
        var vtori = FeedToken.Nov();

        Assert.True(parvi.Length >= 40);
        Assert.NotEqual(parvi, vtori);
        Assert.True(FeedToken.IzglezhdaValiden(parvi));
        Assert.All(parvi, znak =>
            Assert.True(char.IsAsciiLetterOrDigit(znak) || znak is '-' or '_'));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("kratak")]
    [InlineData("с-кирилица-вътре-с-кирилица-вътре-с-кирилица")]
    [InlineData("../../../etc/passwd-aaaaaaaaaaaaaaaaaaaaaaaa")]
    public void Schupen_token_ne_minava_formata(string? token)
    {
        Assert.False(FeedToken.IzglezhdaValiden(token));
    }
}

/// <summary>Препоръчаният интервал по броя продукти (решение 3/15).</summary>
public class FeedIntervalsTests
{
    [Theory]
    [InlineData(50, 30)]
    [InlineData(500, 30)]
    [InlineData(2000, 60)]
    [InlineData(10000, 180)]
    [InlineData(50000, 360)]
    public void Preporakata_raste_s_kataloga(int produkti, int ochakvan)
    {
        Assert.Equal(ochakvan, FeedIntervals.Preporachan(produkti));
    }

    [Fact]
    public void Pozvolenite_intervali_sa_bogatiyat_izbor()
    {
        Assert.Equal([30, 60, 180, 360, 720, 1440, 10080], FeedIntervals.Pozvoleni);
    }
}
