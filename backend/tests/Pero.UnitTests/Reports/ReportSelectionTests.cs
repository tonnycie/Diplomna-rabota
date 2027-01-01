using System.Globalization;
using Pero.Application.Reports;
using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Общият избор на период и сравнение (задача „Анализи → От началото“,
/// Етап 1): „От началото“ без сравнение и без таван, новият таван от 10
/// години за „Персонален“.
/// </summary>
public class ReportSelectionTests
{
    private static readonly DateOnly Dnes = D("31.12.2026");

    private static DateOnly D(string den) =>
        DateOnly.ParseExact(den, "dd.MM.yyyy", CultureInfo.InvariantCulture);

    [Fact]
    public void Ot_nachaloto_e_bez_sravnenie_i_bez_tavan()
    {
        var izbor = ReportSelection.Resolve("all", null, null, "year", Dnes, D("01.01.2010"));

        Assert.Null(izbor.Error);
        Assert.Equal(ReportPreset.OtNachaloto, izbor.Preset);
        Assert.Equal(new Period(D("01.01.2010"), Dnes), izbor.Period);
        Assert.True(izbor.Period.Dni > ReportPeriod.MaksimalniDni);
        Assert.Null(izbor.Comparison);
    }

    /// <summary>Сравнението се проверява и при „От началото“, после не се ползва.</summary>
    [Fact]
    public void Ot_nachaloto_s_nepoznato_sravnenie_e_otkaz()
    {
        var izbor = ReportSelection.Resolve("all", null, null, "decade", Dnes, D("01.01.2010"));

        Assert.Equal("report.unknown_comparison", izbor.Error?.Code);
    }

    [Theory]
    [InlineData("period")]
    [InlineData(null)]
    public void Ot_nachaloto_bez_porachki_e_dneshniyat_den(string? sravnenie)
    {
        var izbor = ReportSelection.Resolve("all", null, null, sravnenie, Dnes);

        Assert.Null(izbor.Error);
        Assert.Equal(new Period(Dnes, Dnes), izbor.Period);
        Assert.Null(izbor.Comparison);
    }

    [Fact]
    public void Personalen_do_3660_dni_minava()
    {
        var izbor = ReportSelection.Resolve("custom", Dnes.AddDays(-3659), Dnes, null, Dnes);

        Assert.Null(izbor.Error);
        Assert.Equal(3660, izbor.Period.Dni);
        Assert.NotNull(izbor.Comparison);
    }

    [Fact]
    public void Personalen_ot_3661_dni_e_otkaz()
    {
        var izbor = ReportSelection.Resolve("custom", Dnes.AddDays(-3660), Dnes, null, Dnes);

        Assert.Equal("report.period_too_long", izbor.Error?.Code);
        Assert.Equal("Избери период до 10 години.", izbor.Error?.Text);
    }

    /// <summary>Първата поръчка не пипа другите периоди: и сравнението им си стои.</summary>
    [Fact]
    public void Parvata_porachka_ne_pipa_drugite_periodi()
    {
        var izbor = ReportSelection.Resolve("month", null, null, "period", Dnes, D("01.01.2010"));

        Assert.Null(izbor.Error);
        Assert.Equal(new Period(D("01.12.2026"), Dnes), izbor.Period);
        Assert.Equal(new Period(D("01.11.2026"), D("30.11.2026")), izbor.Comparison);
    }
}
