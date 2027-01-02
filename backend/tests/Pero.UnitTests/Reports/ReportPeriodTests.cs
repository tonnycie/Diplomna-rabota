using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Периодът и неговият предшественик (Р162).
///
/// Предметът е аритметиката на границите: ден, който се брои два пъти, прави
/// сравнението по-добро, отколкото е, а ден, който се изпуска, го прави
/// по-лошо.
/// </summary>
public class ReportPeriodTests
{
    private static readonly DateOnly Dnes = new(2026, 12, 23);

    // --- Дължина на периода ---------------------------------------------------

    /// <summary>
    /// „Последните 7 дни“ включва ДНЕС: човекът, който го избира сутринта,
    /// иска да види и снощните поръчки.
    /// </summary>
    [Fact]
    public void Poslednite_sedem_dni_vklyuchvat_dnes()
    {
        var period = ReportPeriod.PosledniDni(Dnes, 7);

        Assert.Equal(Dnes, period.Do);
        Assert.Equal(new DateOnly(2026, 12, 17), period.Ot);
        Assert.Equal(7, period.Dni);
    }

    [Fact]
    public void Edin_den_e_period_ot_edin_den_ne_ot_nula()
    {
        var period = ReportPeriod.PosledniDni(Dnes, 1);

        Assert.Equal(Dnes, period.Ot);
        Assert.Equal(Dnes, period.Do);
        Assert.Equal(1, period.Dni);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Nelep_broy_dni_se_pritiska_do_edin(int dni)
    {
        Assert.Equal(1, ReportPeriod.PosledniDni(Dnes, dni).Dni);
    }

    [Fact]
    public void Nad_tavana_se_pritiska_do_tavana()
    {
        Assert.Equal(
            ReportPeriod.MaksimalniDni,
            ReportPeriod.PosledniDni(Dnes, 5000).Dni);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(30, true)]
    [InlineData(3660, true)]
    [InlineData(0, false)]
    [InlineData(3661, false)]
    public void Poznatiyat_broy_dni_se_kazva(int dni, bool poznat)
    {
        Assert.Equal(poznat, ReportPeriod.PoznatBroyDni(dni));
    }

    // --- Предходният период ----------------------------------------------------

    /// <summary>
    /// Предходният завършва в деня ПРЕДИ началото на текущия: без застъпване.
    /// </summary>
    [Fact]
    public void Predishniyat_e_raven_i_ne_se_zastapva()
    {
        var sega = ReportPeriod.PosledniDni(Dnes, 7);
        var predi = ReportPeriod.Predishniyat(sega);

        Assert.Equal(sega.Dni, predi.Dni);
        Assert.Equal(sega.Ot.AddDays(-1), predi.Do);
        Assert.True(predi.Do < sega.Ot);
    }

    [Fact]
    public void Predishniyat_na_edin_den_e_vcherashniyat()
    {
        var predi = ReportPeriod.Predishniyat(ReportPeriod.PosledniDni(Dnes, 1));

        Assert.Equal(Dnes.AddDays(-1), predi.Ot);
        Assert.Equal(Dnes.AddDays(-1), predi.Do);
    }

    /// <summary>Смяната на година не е особен случай — проверява се, защото изглежда така.</summary>
    [Fact]
    public void Predishniyat_minava_prez_smyanata_na_godinata()
    {
        var sega = ReportPeriod.PosledniDni(new DateOnly(2027, 1, 3), 7);
        var predi = ReportPeriod.Predishniyat(sega);

        Assert.Equal(new DateOnly(2026, 12, 21), predi.Ot);
        Assert.Equal(new DateOnly(2026, 12, 27), predi.Do);
    }

    // --- Кофите ----------------------------------------------------------------

    /// <summary>
    /// Седмицата започва в ПОНЕДЕЛНИК: отчет с неделя за начало разцепва всеки
    /// уикенд на две.
    /// </summary>
    [Theory]
    [InlineData(2026, 12, 21, 2026, 12, 21)] // понеделник
    [InlineData(2026, 12, 23, 2026, 12, 21)] // сряда
    [InlineData(2026, 12, 27, 2026, 12, 21)] // неделя
    [InlineData(2026, 12, 28, 2026, 12, 28)] // следващият понеделник
    public void Sedmichnata_kofa_zapochva_v_ponedelnik(
        int godina, int mesec, int den,
        int ochakvanaGodina, int ochakvanMesec, int ochakvanDen)
    {
        var kofa = ReportPeriod.Kofa(new DateOnly(godina, mesec, den), ReportGrouping.Sedmica);

        Assert.Equal(new DateOnly(ochakvanaGodina, ochakvanMesec, ochakvanDen), kofa);
    }

    [Fact]
    public void Mesechnata_kofa_e_parviyat_den()
    {
        var kofa = ReportPeriod.Kofa(new DateOnly(2026, 12, 23), ReportGrouping.Mesec);

        Assert.Equal(new DateOnly(2026, 12, 1), kofa);
    }

    [Fact]
    public void Dnevnata_kofa_e_samiyat_den()
    {
        var den = new DateOnly(2026, 12, 23);

        Assert.Equal(den, ReportPeriod.Kofa(den, ReportGrouping.Den));
    }

    [Fact]
    public void Nepoznato_grupirane_se_chete_kato_dnevno()
    {
        var den = new DateOnly(2026, 12, 23);

        Assert.Equal(den, ReportPeriod.Kofa(den, "izmisleno"));
    }

    [Fact]
    public void Sledvashtata_mesechna_kofa_minava_prez_fevruari()
    {
        var yanuari = new DateOnly(2027, 1, 1);
        var fevruari = ReportPeriod.Sledvashta(yanuari, ReportGrouping.Mesec);

        Assert.Equal(new DateOnly(2027, 2, 1), fevruari);
        Assert.Equal(
            new DateOnly(2027, 3, 1),
            ReportPeriod.Sledvashta(fevruari, ReportGrouping.Mesec));
    }

    // --- Автоматичното групиране ------------------------------------------------

    [Theory]
    [InlineData(7, ReportGrouping.Den)]
    [InlineData(30, ReportGrouping.Den)]
    [InlineData(92, ReportGrouping.Den)]
    [InlineData(93, ReportGrouping.Sedmica)]
    [InlineData(366, ReportGrouping.Sedmica)]
    [InlineData(367, ReportGrouping.Mesec)]
    public void Grupiraneto_sledva_dalzhinata(int dni, string ochakvano)
    {
        Assert.Equal(ochakvano, ReportPeriod.PodrazbiranoGrupirane(dni));
    }

    [Theory]
    [InlineData(ReportGrouping.Den, true)]
    [InlineData(ReportGrouping.Sedmica, true)]
    [InlineData(ReportGrouping.Mesec, true)]
    [InlineData("izmisleno", false)]
    [InlineData(null, false)]
    public void Poznatoto_grupirane_se_kazva(string? grupirane, bool poznato)
    {
        Assert.Equal(poznato, ReportGrouping.Poznato(grupirane));
    }
}
