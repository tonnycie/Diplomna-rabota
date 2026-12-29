using Pero.Domain.Catalog;
using Pero.Domain.Exports;

namespace Pero.UnitTests.Exports;

/// <summary>
/// Регистърът на експортните колони: ключовете са устойчиви (пазят се в
/// профили в базата), имената за WooCommerce са точно колоните от реалния
/// експортен файл, а правилото продукт/вариант решава кое поле на кой ред
/// излиза.
/// </summary>
public class ExportColumnsTests
{
    // --- Регистърът като цяло ----------------------------------------------

    [Fact]
    public void Klyuchovete_sa_unikalni()
    {
        var klyuchove = ExportColumns.All.Select(kolona => kolona.Klyuch).ToList();

        Assert.Equal(klyuchove.Count, klyuchove.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void WC_shablonat_nosi_samo_koloni_s_WC_imena()
    {
        var koloni = ExportColumns.ZaShablon(ExportTemplate.WooCommerce);

        Assert.All(koloni, kolona => Assert.NotNull(kolona.ImeWooCommerce));
    }

    /// <summary>
    /// Имената — дума по дума от заглавния ред на реалния файл
    /// (`wc-product-export-28-12-2026.csv`): чуждият импортер ги разпознава
    /// по тях.
    /// </summary>
    [Fact]
    public void WC_imenata_sa_ot_realniya_fayl()
    {
        var koloni = ExportColumns.ZaShablon(ExportTemplate.WooCommerce);
        var imena = koloni.Select(kolona => kolona.ImeWooCommerce).ToList();

        Assert.Contains("ID", imena);
        Assert.Contains("Вид", imena);
        Assert.Contains("Код", imena);
        Assert.Contains("GTIN, UPC, EAN, or ISBN", imena);
        Assert.Contains("Публикувано", imena);
        Assert.Contains("Редовна цена:", imena);
        Assert.Contains("Промоционална цена:", imena);
        Assert.Contains("Начална дата на намалението", imena);
        Assert.Contains("В наличност?", imena);
        Assert.Contains("Тегло (кг)", imena);
        Assert.Contains("Категории", imena);
        Assert.Contains("Родителски", imena);
        Assert.Contains("Кръстосани продажби", imena);
    }

    [Fact]
    public void Nash_shablonat_sadarzha_vsichko()
    {
        Assert.Equal(ExportColumns.All.Count, ExportColumns.ZaShablon(ExportTemplate.Nash).Count);
    }

    [Fact]
    public void GPSR_i_gravirane_sa_samo_v_nashiya_format()
    {
        foreach (var klyuch in new[]
        {
            "manufacturer_name", "safety_warnings", "engraving_allowed", "engraving_price",
        })
        {
            var kolona = ExportColumns.Po(klyuch);

            Assert.NotNull(kolona);
            Assert.True(kolona!.SamoNash);
        }
    }

    [Fact]
    public void Meta_kolonite_sa_belyazani()
    {
        Assert.True(ExportColumns.Po("meta_title")!.Meta);
        Assert.True(ExportColumns.Po("meta_description")!.Meta);
        Assert.False(ExportColumns.Po("name")!.Meta);
    }

    // --- „Публикувано“ на WooCommerce ----------------------------------------

    [Theory]
    [InlineData(ProductStatus.Published, 1)]
    [InlineData(ProductStatus.PendingReview, 2)]
    [InlineData(ProductStatus.Hidden, 0)]
    [InlineData(ProductStatus.Discontinued, 0)]
    [InlineData(ProductStatus.Draft, -1)]
    [InlineData(ProductStatus.Scheduled, -1)]
    public void WC_publikuvano_mapva_statusite(ProductStatus status, int ochakvano)
    {
        Assert.Equal(ochakvano, ExportColumns.WcPublikuvano(status));
    }

    [Fact]
    public void Roditelskiyat_e_id_dvoetochie_nomer()
    {
        Assert.Equal("id:42", ExportColumns.Roditelski(42));
    }

    // --- Правилото продукт/вариант -------------------------------------------

    [Fact]
    public void Prostiyat_red_nosi_i_produkta_i_varianta()
    {
        var red = Red(ExportRowKind.Prost);

        Assert.Equal("Писалка Атлас", Stoynost(red, "name"));
        Assert.Equal("AT-1", Stoynost(red, "sku"));
        Assert.Equal(100m, Stoynost(red, "price"));
        Assert.Equal("simple", Stoynost(red, "row_kind"));
    }

    [Fact]
    public void Roditelskiyat_red_e_bez_poleta_na_varianta()
    {
        var red = Red(ExportRowKind.Roditel, bezVariant: true);

        Assert.Equal("variable", Stoynost(red, "row_kind"));
        Assert.Null(Stoynost(red, "sku"));
        Assert.Null(Stoynost(red, "price"));
        Assert.Null(Stoynost(red, "stock"));
        Assert.Equal("Писалка Атлас", Stoynost(red, "name"));
    }

    [Fact]
    public void Variaciyata_e_bez_poleta_na_produkta_i_sochi_roditelya()
    {
        var red = Red(ExportRowKind.Variaciya);

        Assert.Equal("variation", Stoynost(red, "row_kind"));
        Assert.Null(Stoynost(red, "product_number"));
        Assert.Null(Stoynost(red, "categories"));
        Assert.Null(Stoynost(red, "description"));
        Assert.Equal("id:7", Stoynost(red, "parent"));
        Assert.Equal("AT-1", Stoynost(red, "sku"));
    }

    [Fact]
    public void Imeto_na_variaciyata_nosi_osite()
    {
        var red = Red(ExportRowKind.Variaciya, osi: [new ExportAxisValue("Цвят", "Черен")]);

        Assert.Equal("Писалка Атлас - Черен", Stoynost(red, "name"));
    }

    // --- Стойностите ----------------------------------------------------------

    [Fact]
    public void Tegloto_v_kilogrami_se_preschita_ot_gramove()
    {
        var red = Red(ExportRowKind.Prost);

        Assert.Equal(15, Stoynost(red, "weight_grams"));
        Assert.Equal(new ExportChislo(0.015m), Stoynost(red, "wc_weight_kg"));
    }

    [Fact]
    public void Nalichnostta_izliza_samo_pri_sleden_variant()
    {
        var red = Red(ExportRowKind.Prost);

        Assert.Equal(5, Stoynost(red, "stock"));

        var nesleden = Red(ExportRowKind.Prost, sledene: false);

        Assert.Null(Stoynost(nesleden, "stock"));
    }

    [Fact]
    public void Kategoriite_sa_pat_sas_strelka_i_zapetaya_mezhdu_tyah()
    {
        var red = Red(ExportRowKind.Prost);

        Assert.Equal("Писалки > Перодръжки, Подаръци", Stoynost(red, "categories"));
    }

    [Fact]
    public void Datite_na_namalenieto_sa_bulgarskiyat_den()
    {
        var red = Red(ExportRowKind.Prost);

        // 21:59:59 UTC на 14.06 е 00:59 на 15.06 българско време.
        Assert.Equal(new DateOnly(2026, 6, 15), Stoynost(red, "sale_from"));
    }

    private static ExportRow Red(
        ExportRowKind vid,
        bool bezVariant = false,
        bool sledene = true,
        IReadOnlyList<ExportAxisValue>? osi = null)
    {
        var produkt = new Product
        {
            Id = Guid.NewGuid(),
            Name = "Писалка Атлас",
            Slug = "pisalka-atlas",
            Status = ProductStatus.Published,
            Kind = ProductKind.Instrument,
        };

        // Номерът го дава базата; в паметта му го слагаме през рефлексия —
        // колоната чете само свойството.
        typeof(Product).GetProperty(nameof(Product.Number))!
            .SetValue(produkt, 7);

        var variant = bezVariant ? null : new ProductVariant
        {
            Id = Guid.NewGuid(),
            ProductId = produkt.Id,
            Sku = "AT-1",
            Price = 100m,
            SalePrice = 80m,
            SaleStartsAt = new DateTimeOffset(2026, 6, 14, 21, 59, 59, TimeSpan.Zero),
            Stock = 5,
            TrackStock = sledene,
            WeightGrams = 15,
        };

        return new ExportRow
        {
            Kind = vid,
            Product = produkt,
            Variant = variant,
            CategoryPaths = ["Писалки > Перодръжки", "Подаръци"],
            BrandNames = ["Марка"],
            TagNames = ["Подарък"],
            Axes = osi ?? [],
            MozheDaSeKupi = variant is not null && sledene,
        };
    }

    private static object? Stoynost(ExportRow red, string klyuch) =>
        ExportColumns.Po(klyuch)!.Stoynost(red);
}
