using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Стрелката до числото (Р162).
///
/// Предметът са трите особени случая, заради които това изобщо е функция:
/// деление на нула, спад до нула и празен магазин. Във всеки от тях наивното
/// `(a - b) / b * 100` казва неистина или гърми.
/// </summary>
public class TrendTests
{
    [Fact]
    public void Ravnite_chisla_sa_ravno()
    {
        var izhod = Trend.Smetni(100m, 100m);

        Assert.Equal(TrendKind.Ravno, izhod.Vid);
        Assert.Equal(0, izhod.Procent);
    }

    [Fact]
    public void Nagore_dava_polozhitelen_procent()
    {
        var izhod = Trend.Smetni(112m, 100m);

        Assert.Equal(TrendKind.Nagore, izhod.Vid);
        Assert.Equal(12, izhod.Procent);
        Assert.Equal(100m, izhod.Predi);
    }

    [Fact]
    public void Nadolu_dava_otricatelen_procent()
    {
        var izhod = Trend.Smetni(80m, 100m);

        Assert.Equal(TrendKind.Nadolu, izhod.Vid);
        Assert.Equal(-20, izhod.Procent);
    }

    /// <summary>
    /// От нула процент НЕ съществува: делението е на нула. Отговорът е дума.
    /// </summary>
    [Fact]
    public void Ot_nula_nagore_e_novo_bez_procent()
    {
        var izhod = Trend.Smetni(500m, 0m);

        Assert.Equal(TrendKind.Novo, izhod.Vid);
        Assert.Null(izhod.Procent);
    }

    [Fact]
    public void Kam_nula_e_minus_sto()
    {
        var izhod = Trend.Smetni(0m, 250m);

        Assert.Equal(TrendKind.Nadolu, izhod.Vid);
        Assert.Equal(-100, izhod.Procent);
    }

    /// <summary>
    /// Празен магазин в двата периода НЕ е „равно“: зелена стрелка до нула
    /// оборот е по-лоша от липсваща стрелка.
    /// </summary>
    [Fact]
    public void Nula_kam_nula_e_nikakvo_dvizhenie()
    {
        var izhod = Trend.Smetni(0m, 0m);

        Assert.Equal(TrendKind.Nikakvo, izhod.Vid);
        Assert.Null(izhod.Procent);
    }

    /// <summary>
    /// Закръгляването е НАВЪН от нулата: 0,5% нагоре става 1%, не 0%.
    /// </summary>
    [Theory]
    [InlineData(100.5, 100, 1)]
    [InlineData(99.5, 100, -1)]
    public void Zakraglyaneto_e_navan_ot_nulata(double sega, double predi, int ochakvan)
    {
        var izhod = Trend.Smetni((decimal)sega, (decimal)predi);

        Assert.Equal(ochakvan, izhod.Procent);
    }

    /// <summary>
    /// Много малка промяна пак показва посока: стрелка нагоре до „0%“ е
    /// противоречие на един ред.
    /// </summary>
    [Fact]
    public void Mnogo_malka_promyana_pak_sochi_posoka()
    {
        var nagore = Trend.Smetni(10000.2m, 10000m);

        Assert.Equal(TrendKind.Nagore, nagore.Vid);
        Assert.Equal(1, nagore.Procent);

        var nadolu = Trend.Smetni(9999.8m, 10000m);

        Assert.Equal(TrendKind.Nadolu, nadolu.Vid);
        Assert.Equal(-1, nadolu.Procent);
    }

    [Fact]
    public void Udvoyavaneto_e_sto_procenta()
    {
        Assert.Equal(100, Trend.Smetni(200m, 100m).Procent);
    }

    [Fact]
    public void Predishnoto_chislo_se_varshta_kakto_e()
    {
        Assert.Equal(1840.55m, Trend.Smetni(0m, 1840.55m).Predi);
    }

    /// <summary>
    /// Печалбата може да е под нулата (Етап 8). Делението е на абсолютната
    /// стойност, затова посоката е вярна: от загуба към печалба е нагоре,
    /// от печалба към загуба — надолу, по-малка загуба — нагоре.
    /// </summary>
    [Theory]
    [InlineData(50, -50, TrendKind.Nagore, 200)]
    [InlineData(-50, 50, TrendKind.Nadolu, -200)]
    [InlineData(-50, -100, TrendKind.Nagore, 50)]
    [InlineData(-100, -50, TrendKind.Nadolu, -100)]
    [InlineData(0, -40, TrendKind.Nagore, 100)]
    public void Pod_nulata_posokata_e_po_chisloto(int sega, int predi, string vid, int procent)
    {
        var izhod = Trend.Smetni(sega, predi);

        Assert.Equal(vid, izhod.Vid);
        Assert.Equal(procent, izhod.Procent);
    }
}
