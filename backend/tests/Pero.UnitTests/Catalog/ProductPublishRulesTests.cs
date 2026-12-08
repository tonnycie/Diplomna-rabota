using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class ProductPublishRulesTests
{
    /// <summary>Пълен продукт — всичко попълнено, един активен вариант с цена и SKU.</summary>
    private static ProductPublishFacts Palen() => new(
        HasCategory: true,
        HasBrand: true,
        HasShortDescription: true,
        HasDescription: true,
        HasManufacturer: true,
        HasEuResponsible: true,
        ImageCount: 6,
        ActiveVariantCount: 1,
        VariantsWithoutPrice: 0,
        VariantsWithoutSku: 0);

    [Fact]
    public void Palen_produkt_nyama_lipsi()
    {
        Assert.Empty(ProductPublishRules.Missing(Palen()));
        Assert.True(ProductPublishRules.IsComplete(Palen()));
    }

    [Fact]
    public void Bez_kategoriya_lipsva_tochno_tya()
    {
        var lipsi = ProductPublishRules.Missing(Palen() with { HasCategory = false });

        var lipsa = Assert.Single(lipsi);
        Assert.Equal("categoryId", lipsa.Field);
    }

    [Fact]
    public void Bez_snimki_lipsva_galeriyata()
    {
        var lipsi = ProductPublishRules.Missing(Palen() with { ImageCount = 0 });

        Assert.Equal("images", Assert.Single(lipsi).Field);
    }

    [Fact]
    public void Bez_variant_lipsva_variantat()
    {
        var lipsi = ProductPublishRules.Missing(Palen() with { ActiveVariantCount = 0 });

        Assert.Equal("variants", Assert.Single(lipsi).Field);
    }

    [Fact]
    public void Variant_bez_cena_se_broi_i_broyat_se_kazva()
    {
        var lipsi = ProductPublishRules.Missing(Palen() with
        {
            ActiveVariantCount = 3,
            VariantsWithoutPrice = 2,
        });

        var lipsa = Assert.Single(lipsi);

        // Числото влиза в съобщението: „два от трите варианта са без цена“ е
        // упътване, а „цените не са попълнени“ е загадка.
        Assert.Equal("variants", lipsa.Field);
        Assert.Contains("2", lipsa.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Dannite_na_proizvoditelya_sa_uslovie_za_publikuvane()
    {
        // Регламент (ЕС) 2023/988, чл. 19. Проучването иска полетата да са
        // условие при публикуване, не проверка след него.
        var bezProizvoditel = ProductPublishRules.Missing(Palen() with { HasManufacturer = false });
        var bezOtgovorno = ProductPublishRules.Missing(Palen() with { HasEuResponsible = false });

        Assert.Equal("manufacturer", Assert.Single(bezProizvoditel).Field);
        Assert.Equal("euResponsible", Assert.Single(bezOtgovorno).Field);
    }

    [Fact]
    public void Prazen_produkt_izbroyava_vsichko_v_reda_na_tabovete()
    {
        var prazen = new ProductPublishFacts(
            HasCategory: false,
            HasBrand: false,
            HasShortDescription: false,
            HasDescription: false,
            HasManufacturer: false,
            HasEuResponsible: false,
            ImageCount: 0,
            ActiveVariantCount: 0,
            VariantsWithoutPrice: 0,
            VariantsWithoutSku: 0);

        var poleta = ProductPublishRules.Missing(prazen).Select(lipsa => lipsa.Field).ToArray();

        // Редът следва табовете във формата: списъкът се чете като маршрут.
        Assert.Equal(
            new[]
            {
                "categoryId",
                "brandId",
                "shortDescription",
                "description",
                "images",
                "variants",
                "manufacturer",
                "euResponsible",
            },
            poleta);
    }

    [Fact]
    public void Dve_lipsi_vrashtat_dve_a_ne_parvata()
    {
        var lipsi = ProductPublishRules.Missing(Palen() with
        {
            HasBrand = false,
            ImageCount = 0,
        });

        // Отказът изброява ВСИЧКО липсващо. Инак редакторът попълва, пробва
        // пак, получава следващата липса и така осем пъти.
        Assert.Equal(2, lipsi.Count);
    }
}
