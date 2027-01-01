using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Средните (задача „Анализи → четири справки“, 2.2, решение 3): общото,
/// делено на броя поръчки; показва се закръгленото, а процентът е от точното.
/// </summary>
public class ReportAverageTests
{
    [Fact]
    public void Broykite_sa_s_edin_znak_a_procentat_e_ot_tochnite()
    {
        var karta = ReportAverage.Karta(
            ReportAverage.Smetni(15m, 7, ReportAverage.ZnaciZaBroyki),
            ReportAverage.Smetni(3m, 2, ReportAverage.ZnaciZaBroyki));

        Assert.Equal(2.1m, karta.Sega);
        Assert.Equal(1.5m, karta.Predi);
        Assert.Equal(TrendKind.Nagore, karta.Trend.Vid);

        // От закръглените 2,1 и 1,5 би излязло +40.
        Assert.Equal(43, karta.Trend.Procent);
    }

    [Fact]
    public void Parite_sa_s_dva_znaka()
    {
        var karta = ReportAverage.Karta(
            ReportAverage.Smetni(473.37m, 7, ReportAverage.ZnaciZaPari),
            ReportAverage.Smetni(162.48m, 2, ReportAverage.ZnaciZaPari));

        Assert.Equal(67.62m, karta.Sega);
        Assert.Equal(81.24m, karta.Predi);
        Assert.Equal(TrendKind.Nadolu, karta.Trend.Vid);
        Assert.Equal(-17, karta.Trend.Procent);
    }

    [Fact]
    public void Bez_porachki_srednata_e_nula()
    {
        var karta = ReportAverage.Karta(
            ReportAverage.Smetni(0m, 0, ReportAverage.ZnaciZaBroyki),
            ReportAverage.Smetni(3m, 2, ReportAverage.ZnaciZaBroyki));

        Assert.Equal(0m, karta.Sega);
        Assert.Equal(1.5m, karta.Predi);
        Assert.Equal(-100, karta.Trend.Procent);
    }

    [Fact]
    public void Ot_nula_e_novo()
    {
        var karta = ReportAverage.Karta(
            ReportAverage.Smetni(15m, 7, ReportAverage.ZnaciZaBroyki),
            ReportAverage.Smetni(0m, 0, ReportAverage.ZnaciZaBroyki));

        Assert.Equal(2.1m, karta.Sega);
        Assert.Equal(0m, karta.Predi);
        Assert.Equal(TrendKind.Novo, karta.Trend.Vid);
        Assert.Null(karta.Trend.Procent);
    }

    [Theory]
    [InlineData(2.5, 1, 1, 2.5)]
    [InlineData(0.25, 1, 1, 0.3)]
    [InlineData(0.005, 1, 2, 0.01)]
    [InlineData(10, 3, 2, 3.33)]
    public void Zakraglyaneto_e_ot_nulata_navan(double sbor, int broy, int znaci, double pokazano) =>
        Assert.Equal((decimal)pokazano, ReportAverage.Smetni((decimal)sbor, broy, znaci).Pokazana);

    [Fact]
    public void Tochnata_stoynost_ne_se_zakraglya()
    {
        var sredna = ReportAverage.Smetni(15m, 7, ReportAverage.ZnaciZaBroyki);

        Assert.Equal(15m / 7, sredna.Tochna);
    }

    /// <summary>Паричната средна е същата като досегашната `RevenueOrders.Sredna`.</summary>
    [Theory]
    [InlineData(473.37, 7)]
    [InlineData(100, 3)]
    [InlineData(0, 0)]
    [InlineData(5, -1)]
    public void Parichnata_e_kato_sredna_na_prihodite(double sbor, int broy) =>
        Assert.Equal(
            RevenueOrders.Sredna((decimal)sbor, broy),
            ReportAverage.Smetni((decimal)sbor, broy, ReportAverage.ZnaciZaPari).Pokazana);

    /// <summary>Точката е сборът ѝ, делен на поръчките ѝ — не средно от дните.</summary>
    [Fact]
    public void Sedmicata_e_sborat_na_sedmicata_a_ne_sredno_ot_dnite()
    {
        // Два дни: 100 € от една поръчка и 20 € от четири.
        var sedmica = ReportAverage.Smetni(100m + 20m, 1 + 4, ReportAverage.ZnaciZaPari);
        var srednoOtDnite = (ReportAverage.Smetni(100m, 1, 2).Pokazana + ReportAverage.Smetni(20m, 4, 2).Pokazana) / 2;

        Assert.Equal(24m, sedmica.Pokazana);
        Assert.NotEqual(srednoOtDnite, sedmica.Pokazana);
    }
}
