using Pero.Domain.Taxes;

namespace Pero.UnitTests.Taxes;

/// <summary>Кои ставки важат за година (задача „… данъци и „Печалба““, 2.4).</summary>
public class TaxYearRulesTests
{
    private static readonly TaxYearRates Firma2025 = new(2025, LegalForms.Firma, 0.10m, 0.05m);
    private static readonly TaxYearRates Et2027 = new(2027, LegalForms.Et, 0.15m, 0m);

    [Fact]
    public void Zapisat_za_godinata()
    {
        var stavki = TaxYearRules.Za([Firma2025, Et2027], 2027);

        Assert.Equal(new TaxYearRates(2027, LegalForms.Et, 0.15m, 0m, IsDefault: false), stavki);
    }

    [Fact]
    public void Inache_nay_blizkata_po_ranna()
    {
        var stavki = TaxYearRules.Za([Firma2025, Et2027], 2026);

        Assert.Equal(2026, stavki.Year);
        Assert.Equal(LegalForms.Firma, stavki.LegalForm);
        Assert.Equal(0.10m, stavki.ProfitRate);
        Assert.Equal(0.05m, stavki.DividendRate);
        Assert.True(stavki.IsDefault);

        // Най-близката по-ранна, не най-ранната.
        Assert.Equal(LegalForms.Et, TaxYearRules.Za([Firma2025, Et2027], 2030).LegalForm);
    }

    [Fact]
    public void Po_kasna_ne_vazhi_nazad()
    {
        // Новата ставка не променя старите справки (решение 9).
        var stavki = TaxYearRules.Za([Et2027], 2026);

        Assert.Equal(TaxYearRules.PoPodrazbirane(2026), stavki);
    }

    [Fact]
    public void Podrazbiraneto_e_firma_10_i_5()
    {
        var stavki = TaxYearRules.Za([], 2027);

        Assert.Equal(new TaxYearRates(2027, LegalForms.Firma, 0.10m, 0.05m, IsDefault: true), stavki);
    }

    [Theory]
    [InlineData("Company", true)]
    [InlineData("SoleTrader", true)]
    [InlineData("company", false)]
    [InlineData("ЕООД", false)]
    [InlineData("", false)]
    public void Vidovete_na_firmata(string vid, bool poznat)
    {
        Assert.Equal(poznat, LegalForms.Poznat(vid));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(0.9999, true)]
    [InlineData(1, false)]
    [InlineData(-0.01, false)]
    [InlineData(0.12345, false)]
    public void Stavkata_e_ot_nula_do_pod_edno_s_chetiri_znaka(decimal stavka, bool validna)
    {
        Assert.Equal(validna, TaxYearRules.ValidnaStavka(stavka));
    }

    [Theory]
    [InlineData(2000, true)]
    [InlineData(2100, true)]
    [InlineData(1999, false)]
    [InlineData(2101, false)]
    public void Godinata_e_ot_2000_do_2100(int godina, bool validna)
    {
        Assert.Equal(validna, TaxYearRules.ValidnaGodina(godina));
    }
}
