using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Групирането и точките на графиката в „Анализи“ (1.2, 1.3).
/// </summary>
public class ReportPointsTests
{
    private static readonly Guid PorachkaA = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid PorachkaB = Guid.Parse("00000000-0000-0000-0000-00000000000b");

    private static ReportLine Red(DateTimeOffset moment, int broyki, decimal chisto, Guid? porachka = null) =>
        new(moment, porachka ?? PorachkaA, broyki, chisto);

    private static DateTimeOffset Utc(int godina, int mesec, int den, int chas, int minuti = 0) =>
        new(godina, mesec, den, chas, minuti, 0, TimeSpan.Zero);

    // --- Групирането ----------------------------------------------------------

    [Theory]
    [InlineData(1, "hour", "hour")]
    [InlineData(2, "day", "day")]
    [InlineData(7, "day", "day")]
    [InlineData(8, "day,week", "day")]
    [InlineData(31, "day,week", "day")]
    [InlineData(32, "day,week,month", "day")]
    [InlineData(92, "day,week,month", "day")]
    [InlineData(93, "day,week,month", "week")]
    [InlineData(366, "day,week,month", "week")]
    [InlineData(367, "week,month", "month")]
    [InlineData(400, "week,month", "month")]
    public void Razreshenoto_zavisi_ot_dalzhinata(int dni, string razresheni, string podrazbirane)
    {
        Assert.Equal(razresheni.Split(','), ReportGroups.Razresheni(dni));
        Assert.Equal(podrazbirane, ReportGroups.PoPodrazbirane(dni));
    }

    [Theory]
    [InlineData(30, "week", "week")]
    [InlineData(30, "month", "day")]
    [InlineData(30, "hour", "day")]
    [InlineData(1, "day", "hour")]
    [InlineData(400, "day", "month")]
    [InlineData(30, null, "day")]
    [InlineData(30, "nonsense", "day")]
    public void Nerazresheno_pada_do_podrazbiraneto_bez_greshka(int dni, string? poiskano, string ochakvano)
    {
        Assert.Equal(ochakvano, ReportGroups.Izberi(dni, poiskano));
    }

    [Fact]
    public void Chasat_ne_e_v_starite_grupiraniya()
    {
        Assert.DoesNotContain(ReportGroups.Chas, ReportGrouping.Vsichki);
        Assert.False(ReportGrouping.Poznato(ReportGroups.Chas));
    }

    // --- По ден ---------------------------------------------------------------

    [Fact]
    public void Praznite_dni_sa_nuli_a_porachkite_sa_razlichni()
    {
        var period = new Period(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 3));

        var tochki = ReportPoints.Postroy(period, ReportGrouping.Den,
        [
            Red(Utc(2026, 12, 1, 10), 2, 10m, PorachkaA),
            Red(Utc(2026, 12, 1, 10), 1, 5m, PorachkaA),
            Red(Utc(2026, 12, 1, 11), 1, 1.11m, PorachkaB),
            Red(Utc(2026, 12, 3, 10), 3, 7m, PorachkaB),
        ]);

        Assert.Equal(3, tochki.Count);
        Assert.Equal(new ReportPoint(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1), null, 4, 16.11m, 2), tochki[0]);
        Assert.Equal(new ReportPoint(new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 2), null, 0, 0m, 0), tochki[1]);
        Assert.Equal(new ReportPoint(new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 3), null, 3, 7m, 1), tochki[2]);
    }

    /// <summary>Денят е български: 22:00 UTC на 30.11 е 00:00 на 1 декември.</summary>
    [Fact]
    public void Denyat_e_po_balgarsko_vreme()
    {
        var period = new Period(new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 1));

        var tochki = ReportPoints.Postroy(period, ReportGrouping.Den,
        [
            Red(Utc(2026, 11, 30, 21, 59), 1, 1m),
            Red(Utc(2026, 11, 30, 22, 0), 3, 3m, PorachkaB),
        ]);

        Assert.Equal(1, tochki[0].Broyki);
        Assert.Equal(3, tochki[1].Broyki);
    }

    // --- По седмица и месец: изрязаните краища ------------------------------

    [Fact]
    public void Parvata_i_poslednata_sedmica_sa_izryazani_do_perioda()
    {
        // 01.12.2026 е вторник, 30.12.2026 — сряда.
        var period = new Period(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 30));

        var tochki = ReportPoints.Postroy(period, ReportGrouping.Sedmica, []);

        Assert.Equal(5, tochki.Count);
        Assert.Equal((new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 6)), (tochki[0].Nachalo, tochki[0].Kray));
        Assert.Equal((new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 13)), (tochki[1].Nachalo, tochki[1].Kray));
        Assert.Equal((new DateOnly(2026, 12, 28), new DateOnly(2026, 12, 30)), (tochki[4].Nachalo, tochki[4].Kray));
        Assert.All(tochki, tochka => Assert.Equal(0, tochka.Broyki));
    }

    [Fact]
    public void Mesecite_sa_izryazani_do_perioda()
    {
        var period = new Period(new DateOnly(2026, 1, 15), new DateOnly(2026, 3, 10));

        var tochki = ReportPoints.Postroy(period, ReportGrouping.Mesec,
        [
            Red(Utc(2026, 2, 28, 12), 2, 20m),
        ]);

        Assert.Equal(3, tochki.Count);
        Assert.Equal((new DateOnly(2026, 1, 15), new DateOnly(2026, 1, 31)), (tochki[0].Nachalo, tochki[0].Kray));
        Assert.Equal((new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28)), (tochki[1].Nachalo, tochki[1].Kray));
        Assert.Equal((new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 10)), (tochki[2].Nachalo, tochki[2].Kray));
        Assert.Equal(20m, tochki[1].Chisto);
    }

    // --- По час ---------------------------------------------------------------

    [Fact]
    public void Po_chas_vinagi_sa_24_kofi()
    {
        var den = new DateOnly(2026, 12, 10);

        var tochki = ReportPoints.Postroy(new Period(den, den), ReportGroups.Chas,
        [
            Red(Utc(2026, 12, 10, 10), 5, 133.34m),
        ]);

        Assert.Equal(24, tochki.Count);
        Assert.Equal(Enumerable.Range(0, 24), tochki.Select(tochka => tochka.Chas!.Value));
        Assert.All(tochki, tochka => Assert.Equal(den, tochka.Nachalo));
        Assert.Equal(5, tochki[12].Broyki);
        Assert.Equal(133.34m, tochki[12].Chisto);
        Assert.Equal(1, tochki[12].Porachki);
        Assert.Equal(5, tochki.Sum(tochka => tochka.Broyki));
    }

    /// <summary>25.10.2026: часовникът се връща — и 00:30, и 01:30 UTC са в час 3.</summary>
    [Fact]
    public void Esenta_povtoreniyat_chas_se_sabira()
    {
        var den = new DateOnly(2026, 10, 25);

        var tochki = ReportPoints.Postroy(new Period(den, den), ReportGroups.Chas,
        [
            Red(Utc(2026, 10, 25, 0, 30), 1, 1m, PorachkaA),
            Red(Utc(2026, 10, 25, 1, 30), 2, 2m, PorachkaB),
        ]);

        Assert.Equal(3, tochki[3].Broyki);
        Assert.Equal(2, tochki[3].Porachki);
        Assert.Equal(3, tochki.Sum(tochka => tochka.Broyki));
    }

    /// <summary>29.03.2026: час 3 го няма — 00:30 UTC е час 2, а 01:30 UTC е час 4.</summary>
    [Fact]
    public void Proletta_lipsvashtiyat_chas_e_nula()
    {
        var den = new DateOnly(2026, 3, 29);

        var tochki = ReportPoints.Postroy(new Period(den, den), ReportGroups.Chas,
        [
            Red(Utc(2026, 3, 29, 0, 30), 1, 1m, PorachkaA),
            Red(Utc(2026, 3, 29, 1, 30), 2, 2m, PorachkaB),
        ]);

        Assert.Equal(24, tochki.Count);
        Assert.Equal(1, tochki[2].Broyki);
        Assert.Equal(0, tochki[3].Broyki);
        Assert.Equal(2, tochki[4].Broyki);
    }

    // --- Видът на реда във файла (задача „Анализи → От началото“, Етап 2) ------

    /// <summary>
    /// За файла видът на реда не зависи от графиката: един ден е по час или по
    /// ден, всичко друго — по ден, седмица или месец, и при 10 години.
    /// </summary>
    [Theory]
    [InlineData(1, "hour,day")]
    [InlineData(2, "day,week,month")]
    [InlineData(30, "day,week,month")]
    [InlineData(731, "day,week,month")]
    [InlineData(3660, "day,week,month")]
    public void Razreshenite_za_fayla(int dni, string razresheni)
    {
        Assert.Equal(razresheni.Split(','), ReportGroups.RazresheniZaFayl(dni));
    }

    [Theory]
    [InlineData(2020, 1, 1, 2021, 12, 31, "day", 731)]
    [InlineData(2020, 1, 1, 2021, 12, 31, "week", 105)]
    [InlineData(2020, 1, 1, 2021, 12, 31, "month", 24)]
    [InlineData(2021, 12, 1, 2021, 12, 30, "day", 30)]
    [InlineData(2021, 12, 1, 2021, 12, 30, "week", 5)]
    [InlineData(2021, 12, 1, 2021, 12, 30, "month", 1)]
    [InlineData(2021, 12, 10, 2021, 12, 10, "hour", 24)]
    [InlineData(2021, 12, 10, 2021, 12, 10, "day", 1)]
    public void Kolko_kofi_bez_da_gi_stroi(int g1, int m1, int d1, int g2, int m2, int d2, string grupirane, int broy)
    {
        var period = new Period(new DateOnly(g1, m1, d1), new DateOnly(g2, m2, d2));

        Assert.Equal(broy, ReportPoints.KolkoKofi(period, grupirane));
        Assert.Equal(broy, ReportPoints.Postroy(period, grupirane, []).Count);
    }

    /// <summary>
    /// Броят е броят на построените точки — за 1000 случайни периода до 10
    /// години (фиксирано семе) и за всеки вид ред.
    /// </summary>
    [Fact]
    public void Kolko_kofi_e_kolkoto_postroy_za_sluchayni_periodi()
    {
        var sluchaen = new Random(20261231);
        var parvi = new DateOnly(2015, 1, 1).DayNumber;

        for (var i = 0; i < 1000; i++)
        {
            var ot = DateOnly.FromDayNumber(parvi + sluchaen.Next(0, 4400));
            var period = new Period(ot, ot.AddDays(sluchaen.Next(0, ReportPeriod.MaksimalniDni)));

            foreach (var grupirane in ReportGroups.Vsichki)
            {
                Assert.True(
                    ReportPoints.Postroy(period, grupirane, []).Count == ReportPoints.KolkoKofi(period, grupirane),
                    $"{period.Ot}–{period.Do}, {grupirane}");
            }
        }
    }
}
