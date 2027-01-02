using Pero.Domain.Reports;
using Pero.Domain.Taxes;

namespace Pero.UnitTests.Reports;

/// <summary>Данъкът върху печалбата за период, по календарни години (задача „… „Печалба““, 2.7).</summary>
public class ProfitTaxTests
{
    private static ProfitLine Poracha(DateTimeOffset moment, decimal pechalba) =>
        new(moment, new ProfitSums(0m, 0m, 0m, 0m, 0m, pechalba, 1, 0, 0));

    private static readonly Period Mart2027 = new(new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31));

    private static IReadOnlyList<ProfitLine> Scenata() =>
        ProfitSplitTests.Scenata()
            .Where(red => RevenueOrders.ZaPrihodiBroi(red.Status, null))
            .Select(red => new ProfitLine(red.Moment, red.Sumi))
            .ToList();

    [Fact]
    public void Kontrolnata_scena_firma_10_i_5()
    {
        var danak = ProfitTax.Smetni(Scenata(), Mart2027, []);

        Assert.Equal(10.92m, danak.ProfitTax);
        Assert.Equal(4.91m, danak.DividendTax);
        Assert.Equal(93.36m, danak.Left);

        var godina = Assert.Single(danak.Years);

        Assert.Equal(new YearTax(2027, LegalForms.Firma, 109.19m, 0.10m, 10.92m, 0.05m, 4.91m, IsDefault: true), godina);
    }

    [Fact]
    public void Kontrolnata_scena_et_15()
    {
        var danak = ProfitTax.Smetni(Scenata(), Mart2027, [new TaxYearRates(2027, LegalForms.Et, 0.15m, 0.05m)]);

        // При ЕТ дивидент няма, каквато и ставка да е записана.
        Assert.Equal(16.38m, danak.ProfitTax);
        Assert.Equal(0m, danak.DividendTax);
        Assert.Equal(92.81m, danak.Left);
        Assert.False(Assert.Single(danak.Years).IsDefault);
    }

    [Fact]
    public void Godina_na_zaguba_dava_nula_a_ne_namalenie()
    {
        // −50,00 през 2026 и 200,00 през 2027: 20,00, не 15,00 (решение 15).
        var period = new Period(new DateOnly(2026, 6, 1), new DateOnly(2027, 6, 30));
        var danak = ProfitTax.Smetni(
            [
                Poracha(new DateTimeOffset(2026, 7, 1, 10, 0, 0, TimeSpan.Zero), -50.00m),
                Poracha(new DateTimeOffset(2027, 2, 1, 10, 0, 0, TimeSpan.Zero), 200.00m),
            ],
            period,
            []);

        Assert.Equal(20.00m, danak.ProfitTax);
        Assert.Equal([2026, 2027], danak.Years.Select(red => red.Year));
        Assert.Equal(0m, danak.Years[0].ProfitTax);
        Assert.Equal(0m, danak.Years[0].DividendTax);

        // Дивидентът: (200 − 20) × 5%; „Остава“ е печалбата минус двата данъка.
        Assert.Equal(9.00m, danak.DividendTax);
        Assert.Equal(150.00m - 20.00m - 9.00m, danak.Left);
    }

    [Fact]
    public void Godinata_e_po_balgarskiya_den()
    {
        // 31.12 в 23:30 UTC е 01:30 на 1 януари в София: следващата година.
        var period = new Period(new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 31));
        var danak = ProfitTax.Smetni(
            [Poracha(new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero), 100.00m)],
            period,
            [new TaxYearRates(2026, LegalForms.Firma, 0.10m, 0.05m), new TaxYearRates(2027, LegalForms.Et, 0.15m, 0m)]);

        Assert.Equal(0m, danak.Years.Single(red => red.Year == 2026).Profit);
        Assert.Equal(100.00m, danak.Years.Single(red => red.Year == 2027).Profit);
        Assert.Equal(15.00m, danak.ProfitTax);
    }

    [Fact]
    public void Vsyaka_godina_sas_svoite_stavki()
    {
        var period = new Period(new DateOnly(2025, 1, 1), new DateOnly(2026, 12, 31));
        var danak = ProfitTax.Smetni(
            [
                Poracha(new DateTimeOffset(2025, 5, 1, 10, 0, 0, TimeSpan.Zero), 1000.00m),
                Poracha(new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero), 1000.00m),
            ],
            period,
            [new TaxYearRates(2026, LegalForms.Firma, 0.20m, 0.10m)]);

        // 2025 — подразбирането (10% и 5%); 2026 — записът.
        Assert.Equal(100.00m + 200.00m, danak.ProfitTax);
        Assert.Equal(45.00m + 80.00m, danak.DividendTax);
        Assert.True(danak.Years[0].IsDefault);
        Assert.False(danak.Years[1].IsDefault);
    }

    [Fact]
    public void Poracha_izvan_perioda_ne_vliza()
    {
        var danak = ProfitTax.Smetni(
            [Poracha(new DateTimeOffset(2027, 4, 1, 10, 0, 0, TimeSpan.Zero), 500.00m)],
            Mart2027,
            []);

        Assert.Equal(0m, danak.ProfitTax);
        Assert.Equal(0m, danak.Left);
    }

    [Fact]
    public void Primerat_ot_hilyada_evro()
    {
        var primer = ProfitTax.ZaGodina(1000.00m, TaxYearRules.PoPodrazbirane(2027));

        Assert.Equal(100.00m, primer.ProfitTax);
        Assert.Equal(45.00m, primer.DividendTax);
        Assert.Equal(855.00m, 1000.00m - primer.ProfitTax - primer.DividendTax);
    }

    [Fact]
    public void Zakraglyava_se_navan_ot_nulata()
    {
        // 0,05 × 10% = 0,005 → 0,01.
        var godina = ProfitTax.ZaGodina(0.05m, new TaxYearRates(2027, LegalForms.Firma, 0.10m, 0m));

        Assert.Equal(0.01m, godina.ProfitTax);
    }
}
