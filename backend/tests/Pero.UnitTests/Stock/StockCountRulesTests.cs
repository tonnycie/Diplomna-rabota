using Pero.Domain.Stock;

namespace Pero.UnitTests.Stock;

/// <summary>Р205: брои се рафтът, а запазеното го вади сървърът.</summary>
public class StockCountRulesTests
{
    /// <summary>Ред 4 от таблица А: 27 за продажба, 3 запазени, преброени 29.</summary>
    [Fact]
    public void Prebroyavaneto_se_sravnyava_s_rafta()
    {
        var izhod = StockMovementRules.SmetniKorekciya(27, 29, "Преброено", zapazeno: 3);

        Assert.True(izhod.Valid);
        Assert.Equal(-1, izhod.Promyana);
        Assert.Equal(26, izhod.NalichnostSled);
    }

    /// <summary>При 12 за продажба и 3 чакащи на рафта има 15: нищо не се е сменило.</summary>
    [Fact]
    public void Prebroeno_kolkoto_na_rafta_ne_e_promyana()
    {
        var izhod = StockMovementRules.SmetniKorekciya(12, 15, "Преброено", zapazeno: 3);

        Assert.False(izhod.Valid);
        Assert.Equal(StockMovementCodes.ZeroQuantity, izhod.Kod);
    }

    [Fact]
    public void Pod_zapazenoto_se_otkazva_s_dvete_chisla()
    {
        var izhod = StockMovementRules.SmetniKorekciya(12, 2, "Преброено", zapazeno: 3);

        Assert.False(izhod.Valid);
        Assert.Equal("stock.below_reserved", izhod.Kod);
        Assert.Equal(
            "Преброил си 2, а 3 са запазени в поръчки. Провери рафта или откажи поръчка.",
            izhod.Saobshtenie);
    }

    /// <summary>Точно колкото запазените: за продажба остава нула, но отказ няма.</summary>
    [Fact]
    public void Kolkoto_zapazenoto_ostavya_nula()
    {
        var izhod = StockMovementRules.SmetniKorekciya(12, 3, "Преброено", zapazeno: 3);

        Assert.True(izhod.Valid);
        Assert.Equal(-12, izhod.Promyana);
        Assert.Equal(0, izhod.NalichnostSled);
    }

    [Theory]
    [InlineData(StockMovementKind.Initial)]
    [InlineData(StockMovementKind.Receipt)]
    public void Novite_vidove_dobavyat_bez_prichina(string vid)
    {
        Assert.True(StockMovementKind.Poznat(vid));
        Assert.Equal(1, StockMovementRules.Znak(vid));
        Assert.False(StockMovementRules.IskaPrichina(vid));

        var izhod = StockMovementRules.Smetni(new DvizhenieFakti(vid, 20, 7, null));

        Assert.True(izhod.Valid);
        Assert.Equal(20, izhod.Promyana);
        Assert.Equal(27, izhod.NalichnostSled);
    }
}
