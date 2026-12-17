using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class VariantMatrixTests
{
    private static readonly Guid Cvyat = Guid.Parse("00000000-0000-0000-0000-0000000000c1");
    private static readonly Guid Pero = Guid.Parse("00000000-0000-0000-0000-0000000000c2");

    private static readonly Guid Cheren = Guid.Parse("00000000-0000-0000-0000-000000000011");
    private static readonly Guid Sin = Guid.Parse("00000000-0000-0000-0000-000000000012");

    private static readonly Guid EF = Guid.Parse("00000000-0000-0000-0000-000000000021");
    private static readonly Guid M = Guid.Parse("00000000-0000-0000-0000-000000000022");

    /// <summary>
    /// Сцената: черен с EF и с M, син само с EF. Тоест „син + M“ е
    /// НЕВЪЗМОЖНО съчетание, а не изчерпано.
    /// </summary>
    private static VariantFact[] Scena() =>
    [
        Variant(1, Cheren, EF, nalichen: true),
        Variant(2, Cheren, M, nalichen: false),
        Variant(3, Sin, EF, nalichen: true),
    ];

    private static VariantFact Variant(int nomer, Guid cvyat, Guid pero, bool nalichen) =>
        new(
            Guid.Parse($"00000000-0000-0000-0000-00000000000{nomer}"),
            new Dictionary<Guid, Guid> { [Cvyat] = cvyat, [Pero] = pero },
            IsActive: true,
            InStock: nalichen);

    private static Dictionary<Guid, Guid> Izbor(Guid? cvyat = null, Guid? pero = null)
    {
        var izbor = new Dictionary<Guid, Guid>();
        if (cvyat is { } c) { izbor[Cvyat] = c; }
        if (pero is { } p) { izbor[Pero] = p; }
        return izbor;
    }

    /// <summary>
    /// О33 за вариантите: изборът на цвят не прави останалите цветове
    /// невъзможни. Своята ос не се брои срещу себе си — инак вторият цвят
    /// става недостижим и посетителят трябва да нулира избора си.
    /// </summary>
    [Fact]
    public void Izborat_na_cvyat_ne_pravi_drugite_cvetove_nevazmozhni()
    {
        var sastoyanie = VariantMatrix.Sastoyanie(Scena(), Izbor(cvyat: Cheren), Cvyat, Sin);

        Assert.Equal(AxisValueState.Available, sastoyanie);
    }

    [Fact]
    public void Nevazmozhnoto_sachetanie_se_razlichava_ot_izcherpanoto()
    {
        // Син + M не съществува изобщо.
        Assert.Equal(
            AxisValueState.Impossible,
            VariantMatrix.Sastoyanie(Scena(), Izbor(cvyat: Sin), Pero, M));

        // Черен + M съществува, но е изчерпан.
        Assert.Equal(
            AxisValueState.OutOfStock,
            VariantMatrix.Sastoyanie(Scena(), Izbor(cvyat: Cheren), Pero, M));
    }

    /// <summary>
    /// Без избор нито една стойност не е невъзможна — но „възможна“ и
    /// „налична“ са различни неща: M го има само в черно, а черното с M е
    /// изчерпано, значи M е изчерпано, не невъзможно.
    /// </summary>
    [Fact]
    public void Bez_izbor_nito_edna_stoynost_ne_e_nevazmozhna()
    {
        var prazen = Izbor();

        Assert.Equal(AxisValueState.Available, VariantMatrix.Sastoyanie(Scena(), prazen, Cvyat, Sin));
        Assert.Equal(AxisValueState.Available, VariantMatrix.Sastoyanie(Scena(), prazen, Pero, EF));
        Assert.Equal(AxisValueState.OutOfStock, VariantMatrix.Sastoyanie(Scena(), prazen, Pero, M));
    }

    [Fact]
    public void Izklyucheniyat_variant_ne_uchastva()
    {
        VariantFact[] scena =
        [
            Variant(1, Cheren, EF, nalichen: true),
            Variant(2, Sin, EF, nalichen: true) with { IsActive = false },
        ];

        Assert.Equal(AxisValueState.Impossible, VariantMatrix.Sastoyanie(scena, Izbor(), Cvyat, Sin));
    }

    [Fact]
    public void Palniyat_izbor_namira_svoya_variant()
    {
        var nameren = VariantMatrix.Nameri(Scena(), Izbor(cvyat: Sin, pero: EF));

        Assert.NotNull(nameren);
        Assert.Equal(Guid.Parse("00000000-0000-0000-0000-000000000003"), nameren!.Value.VariantId);
    }

    [Fact]
    public void Nepalniyat_izbor_ne_namira_variant()
    {
        Assert.Null(VariantMatrix.Nameri(Scena(), Izbor(cvyat: Sin)));
    }

    [Fact]
    public void Nevazmozhnoto_sachetanie_ne_namira_variant()
    {
        Assert.Null(VariantMatrix.Nameri(Scena(), Izbor(cvyat: Sin, pero: M)));
    }

    /// <summary>
    /// Страница, която се отваря на изчерпан вариант, изглежда като изчерпан
    /// продукт — а проучването брои точно това за „задънен край“.
    /// </summary>
    [Fact]
    public void Po_podrazbirane_se_izbira_nalichen_variant()
    {
        VariantFact[] scena =
        [
            Variant(1, Cheren, M, nalichen: false),
            Variant(2, Sin, EF, nalichen: true),
        ];

        var izbran = VariantMatrix.PoPodrazbirane(scena);

        Assert.NotNull(izbran);
        Assert.True(izbran!.Value.InStock);
    }

    [Fact]
    public void Kogato_vsichki_sa_izcherpani_se_vzima_parviyat()
    {
        VariantFact[] scena =
        [
            Variant(1, Cheren, M, nalichen: false),
            Variant(2, Sin, EF, nalichen: false),
        ];

        var izbran = VariantMatrix.PoPodrazbirane(scena);

        Assert.NotNull(izbran);
        Assert.Equal(Guid.Parse("00000000-0000-0000-0000-000000000001"), izbran!.Value.VariantId);
    }

    [Fact]
    public void Bez_aktivni_varianti_nyama_podrazbirane()
    {
        Assert.Null(VariantMatrix.PoPodrazbirane([]));
    }
}
