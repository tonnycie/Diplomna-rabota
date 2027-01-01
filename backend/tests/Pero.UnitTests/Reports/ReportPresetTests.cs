using System.Globalization;
using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Готовите периоди и двете сравнения (задача „Анализи“, 1.1). Редовете са
/// контролната таблица от заданието, дума по дума.
/// </summary>
public class ReportPresetTests
{
    private static DateOnly D(string den) =>
        DateOnly.ParseExact(den, "dd.MM.yyyy", CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("30.12.2026", "week", "28.12.2026", "30.12.2026", "21.12.2026", "23.12.2026", "28.12.2025", "30.12.2025")]
    [InlineData("30.12.2026", "last-week", "21.12.2026", "27.12.2026", "14.12.2026", "20.12.2026", "21.12.2025", "27.12.2025")]
    [InlineData("30.12.2026", "month", "01.12.2026", "30.12.2026", "01.11.2026", "30.11.2026", "01.12.2025", "30.12.2025")]
    [InlineData("15.12.2026", "month", "01.12.2026", "15.12.2026", "01.11.2026", "15.11.2026", "01.12.2025", "15.12.2025")]
    [InlineData("31.12.2026", "month", "01.12.2026", "31.12.2026", "01.11.2026", "30.11.2026", "01.12.2025", "31.12.2025")]
    [InlineData("30.12.2026", "last-month", "01.11.2026", "30.11.2026", "01.10.2026", "31.10.2026", "01.11.2025", "30.11.2025")]
    [InlineData("30.12.2026", "quarter", "01.10.2026", "30.12.2026", "01.07.2026", "30.09.2026", "01.10.2025", "30.12.2025")]
    [InlineData("30.12.2026", "last-quarter", "01.07.2026", "30.09.2026", "01.04.2026", "30.06.2026", "01.07.2025", "30.09.2025")]
    [InlineData("30.12.2026", "year", "01.01.2026", "30.12.2026", "01.01.2025", "30.12.2025", "01.01.2025", "30.12.2025")]
    [InlineData("30.12.2026", "last-year", "01.01.2025", "31.12.2025", "01.01.2024", "31.12.2024", "01.01.2024", "31.12.2024")]
    [InlineData("01.01.2027", "week", "28.12.2026", "01.01.2027", "21.12.2026", "25.12.2026", "28.12.2025", "01.01.2026")]
    [InlineData("29.02.2028", "month", "01.02.2028", "29.02.2028", "01.01.2028", "29.01.2028", "01.02.2027", "28.02.2027")]
    [InlineData("31.03.2028", "month", "01.03.2028", "31.03.2028", "01.02.2028", "29.02.2028", "01.03.2027", "31.03.2027")]
    public void Kontrolnite_dati_ot_zadanieto(
        string dnes,
        string kod,
        string ot,
        string doKoga,
        string predhodenOt,
        string predhodenDo,
        string godinaOt,
        string godinaDo)
    {
        var period = ReportPreset.Obhvat(kod, D(dnes));

        Assert.NotNull(period);
        Assert.Equal(new Period(D(ot), D(doKoga)), period.Value);
        Assert.Equal(
            new Period(D(predhodenOt), D(predhodenDo)),
            ReportPreset.Sravnenie(kod, period.Value, ReportComparison.Period));
        Assert.Equal(
            new Period(D(godinaOt), D(godinaDo)),
            ReportPreset.Sravnenie(kod, period.Value, ReportComparison.Godina));
    }

    [Fact]
    public void Dnes_i_vchera_se_sravnyavat_s_denya_predi_tyah()
    {
        var dnes = D("30.12.2026");
        var period = ReportPreset.Obhvat(ReportPreset.Dnes, dnes)!.Value;
        var vchera = ReportPreset.Obhvat(ReportPreset.Vchera, dnes)!.Value;

        Assert.Equal(new Period(dnes, dnes), period);
        Assert.Equal(new Period(D("29.12.2026"), D("29.12.2026")), vchera);
        Assert.Equal(
            new Period(D("29.12.2026"), D("29.12.2026")),
            ReportPreset.Sravnenie(ReportPreset.Dnes, period, ReportComparison.Period));
        Assert.Equal(
            new Period(D("28.12.2026"), D("28.12.2026")),
            ReportPreset.Sravnenie(ReportPreset.Vchera, vchera, ReportComparison.Period));
    }

    /// <summary>„Персонален“ няма готов период и се сравнява с равния преди него (Р162).</summary>
    [Fact]
    public void Personalen_se_sravnyava_s_ravniya_period_predi_nego()
    {
        Assert.Null(ReportPreset.Obhvat(ReportPreset.Personalen, D("30.12.2026")));

        var izbran = new Period(D("10.12.2026"), D("19.12.2026"));

        Assert.Equal(
            new Period(D("30.11.2026"), D("09.12.2026")),
            ReportPreset.Sravnenie(ReportPreset.Personalen, izbran, ReportComparison.Period));
        Assert.Equal(
            new Period(D("10.12.2025"), D("19.12.2025")),
            ReportPreset.Sravnenie(ReportPreset.Personalen, izbran, ReportComparison.Godina));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("Month", false)]
    [InlineData("30", false)]
    [InlineData("month", true)]
    [InlineData("custom", true)]
    public void Poznatite_kodove(string? kod, bool poznat)
    {
        Assert.Equal(poznat, ReportPreset.Poznat(kod));
    }

    [Fact]
    public void Nepoznat_kod_nyama_period()
    {
        Assert.Null(ReportPreset.Obhvat("decade", D("30.12.2026")));
    }

    [Theory]
    [InlineData("year", true)]
    [InlineData("period", true)]
    [InlineData("Year", false)]
    [InlineData(null, false)]
    public void Poznatite_sravneniya(string? vid, bool poznato)
    {
        Assert.Equal(poznato, ReportComparison.Poznato(vid));
    }

    /// <summary>Всички десет готови периода включват днес или завършват преди него.</summary>
    [Fact]
    public void Nikoy_gotov_period_ne_stiga_sled_dnes()
    {
        var dnes = D("30.12.2026");

        foreach (var kod in ReportPreset.Vsichki.Where(kod => kod is not (ReportPreset.Personalen or ReportPreset.OtNachaloto)))
        {
            var period = ReportPreset.Obhvat(kod, dnes)!.Value;

            Assert.True(period.Ot <= period.Do, kod);
            Assert.True(period.Do <= dnes, kod);
        }
    }

    // --- „От началото“ (задача „Анализи → От началото“, Етап 1) -----------------

    /// <summary>
    /// От деня на първата поръчка до днес. Без поръчки, или с първа поръчка след
    /// днес (часовникът на сървъра е назад), периодът е само днешният ден.
    /// </summary>
    [Theory]
    [InlineData("02.12.2020", "31.12.2026", "02.12.2020", "31.12.2026", 2221)]
    [InlineData(null, "31.12.2026", "31.12.2026", "31.12.2026", 1)]
    [InlineData("05.01.2027", "31.12.2026", "31.12.2026", "31.12.2026", 1)]
    [InlineData("31.12.2026", "31.12.2026", "31.12.2026", "31.12.2026", 1)]
    public void Ot_nachaloto_e_ot_parvata_porachka_do_dnes(
        string? parva,
        string dnes,
        string ot,
        string doKoga,
        int dni)
    {
        var period = ReportPreset.NachaloDoDnes(parva is null ? null : D(parva), D(dnes));

        Assert.Equal(new Period(D(ot), D(doKoga)), period);
        Assert.Equal(dni, period.Dni);
    }

    /// <summary>
    /// „От началото“ е познат код, стои преди „Персонален“ и няма готов период:
    /// като при `custom`, отговорът иска данни.
    /// </summary>
    [Fact]
    public void Ot_nachaloto_e_poznat_kod_bez_gotov_period()
    {
        Assert.Equal("all", ReportPreset.OtNachaloto);
        Assert.True(ReportPreset.Poznat("all"));
        Assert.Null(ReportPreset.Obhvat(ReportPreset.OtNachaloto, D("31.12.2026")));
        Assert.Equal(
            [ReportPreset.OtNachaloto, ReportPreset.Personalen],
            ReportPreset.Vsichki.TakeLast(2));
        Assert.Equal(12, ReportPreset.Vsichki.Length);
    }
}
