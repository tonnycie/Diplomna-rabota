using Pero.Domain.Imports;
using Pero.Application.Imports;

namespace Pero.UnitTests.Imports;

/// <summary>
/// Разпознаването на източника и предложеното съпоставяне — по заглавията от
/// реалните файлове (`01-woocommerce-csv.md`, `05-magento.md`).
/// </summary>
public class ImportFieldsTests
{
    private static readonly string[] WcZaglavki =
    [
        "ID", "Вид", "Код", "GTIN, UPC, EAN, or ISBN", "Име", "Публикувано",
        "Кратко описание", "Описание", "Редовна цена:", "Категории", "Изображения",
        "Мета: rank_math_seo_score", "Име на атрибута 1", "Стойност(и) на атрибута 1",
        "Състояние на таксата",
    ];

    private static readonly string[] MagentoZaglavki =
    [
        "sku", "product_type", "store_view_code", "name", "price",
        "attribute_set_code", "categories",
    ];

    private static readonly string[] NashiZaglavki =
    [
        "№", "Системно ID", "Вид", "Код", "GTIN", "Име", "Редовна цена", "Категории",
    ];

    [Fact]
    public void WooCommerce_se_razpoznava()
    {
        Assert.Equal(ImportSource.WooCommerce, ImportFields.Detect(WcZaglavki));
    }

    [Fact]
    public void Magento_se_razpoznava()
    {
        Assert.Equal(ImportSource.Magento, ImportFields.Detect(MagentoZaglavki));
    }

    [Fact]
    public void Nashiyat_format_se_razpoznava()
    {
        Assert.Equal(ImportSource.Nash, ImportFields.Detect(NashiZaglavki));
    }

    [Theory]
    [InlineData("Редовна цена:", "price")]
    [InlineData("Код", "sku")]
    [InlineData("GTIN, UPC, EAN, or ISBN", "gtin")]
    [InlineData("Вид", "row_kind")]
    [InlineData("Изображения", "images")]
    [InlineData("Име на атрибута 1", ImportFields.AttributeName)]
    [InlineData("Стойност(и) на атрибута 3", ImportFields.AttributeValue)]
    public void WC_kolonite_se_mapvat(string zaglavka, string pole)
    {
        Assert.Equal(pole, ImportFields.Suggest(ImportSource.WooCommerce, zaglavka));
    }

    /// <summary>Данъците се игнорират (решение 19), чуждото SEO не се внася (решение 10).</summary>
    [Theory]
    [InlineData("Състояние на таксата")]
    [InlineData("Клас на такса")]
    [InlineData("Мета: rank_math_description")]
    [InlineData("Атрибутът 1 е видим")]
    public void Ignoriranite_WC_koloni_sa_bez_predlozhenie(string zaglavka)
    {
        Assert.Null(ImportFields.Suggest(ImportSource.WooCommerce, zaglavka));
    }

    [Theory]
    [InlineData("sku", "sku")]
    [InlineData("special_price", "sale_price")]
    [InlineData("configurable_variations", ImportFields.MagentoVariations)]
    [InlineData("additional_attributes", ImportFields.MagentoAttributes)]
    [InlineData("base_image", "images")]
    [InlineData("additional_images", "images")]
    public void Magento_kolonite_se_mapvat(string zaglavka, string pole)
    {
        Assert.Equal(pole, ImportFields.Suggest(ImportSource.Magento, zaglavka));
    }

    /// <summary>Magento SEO колоните не се внасят (решение 10).</summary>
    [Theory]
    [InlineData("meta_title")]
    [InlineData("meta_description")]
    [InlineData("attribute_set_code")]
    public void Ignoriranite_Magento_koloni_sa_bez_predlozhenie(string zaglavka)
    {
        Assert.Null(ImportFields.Suggest(ImportSource.Magento, zaglavka));
    }

    /// <summary>Статусът не се импортира отникъде: импортът никога не публикува (решение 5).</summary>
    [Fact]
    public void Statusat_ne_e_celevo_pole()
    {
        Assert.False(ImportFields.Poznat("status"));
        Assert.DoesNotContain(ImportFields.All, pole => pole.Key == "status");
    }
}

/// <summary>Чистенето на Gutenberg коментарите (решение 20).</summary>
public class GutenbergTextTests
{
    [Fact]
    public void Wp_komentarite_se_mahat_izcyalo()
    {
        var mrasen = "<!-- wp:paragraph --><p>Текст.</p><!-- /wp:paragraph -->"
            + "<!-- wp:list {\"ordered\":true} --><ul><li>Ред</li></ul><!-- /wp:list -->";

        Assert.Equal("<p>Текст.</p><ul><li>Ред</li></ul>", GutenbergText.Clean(mrasen));
    }

    [Fact]
    public void Obiknoven_HTML_komentar_ne_se_pipa()
    {
        var tekst = "<p>Преди<!-- бележка -->след</p>";

        Assert.Equal(tekst, GutenbergText.Clean(tekst));
    }

    [Fact]
    public void Prazno_dava_prazen_niz()
    {
        Assert.Equal(string.Empty, GutenbergText.Clean(null));
        Assert.Equal(string.Empty, GutenbergText.Clean(string.Empty));
    }
}
