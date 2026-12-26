using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Попълването на празните кофи (Етап 14).
///
/// Това е цялата причина класът да съществува: заявка с `GROUP BY` връща само
/// дните с поръчка, а графика, построена от тях, прескача тихите дни и показва
/// форма, която не е истинската.
/// </summary>
public class SalesBucketsTests
{
    private static Period Period(int otDen, int doDen) =>
        new(new DateOnly(2026, 12, otDen), new DateOnly(2026, 12, doDen));

    private static SalesBucket Red(int den, decimal oborot, int porachki = 1) =>
        new(new DateOnly(2026, 12, den), oborot, porachki);

    // --- Попълването -----------------------------------------------------------

    [Fact]
    public void Prazniyat_den_vliza_s_nula()
    {
        var redove = SalesBuckets.Popalni(
            Period(21, 25),
            ReportGrouping.Den,
            [Red(21, 100m), Red(25, 50m)]);

        Assert.Equal(5, redove.Count);
        Assert.Equal(100m, redove[0].Oborot);
        Assert.Equal(0m, redove[1].Oborot);
        Assert.Equal(0m, redove[2].Oborot);
        Assert.Equal(0m, redove[3].Oborot);
        Assert.Equal(50m, redove[4].Oborot);
    }

    [Fact]
    public void Prazniyat_den_e_i_s_nula_porachki()
    {
        var redove = SalesBuckets.Popalni(Period(21, 23), ReportGrouping.Den, [Red(22, 80m, 3)]);

        Assert.Equal(0, redove[0].Porachki);
        Assert.Equal(3, redove[1].Porachki);
        Assert.Equal(0, redove[2].Porachki);
    }

    /// <summary>Напълно празен период пак дава редове — графиката има форма, само че плоска.</summary>
    [Fact]
    public void Prazen_period_dava_redove_s_nuli()
    {
        var redove = SalesBuckets.Popalni(Period(21, 23), ReportGrouping.Den, []);

        Assert.Equal(3, redove.Count);
        Assert.All(redove, red => Assert.Equal(0m, red.Oborot));
    }

    [Fact]
    public void Redovete_sa_podredeni_po_vreme()
    {
        var redove = SalesBuckets.Popalni(
            Period(21, 24),
            ReportGrouping.Den,
            [Red(24, 10m), Red(21, 20m)]);

        Assert.Equal(new DateOnly(2026, 12, 21), redove[0].Kofa);
        Assert.Equal(new DateOnly(2026, 12, 24), redove[3].Kofa);
    }

    [Fact]
    public void Edin_den_dava_edna_kofa()
    {
        var redove = SalesBuckets.Popalni(Period(23, 23), ReportGrouping.Den, [Red(23, 40m)]);

        Assert.Single(redove);
        Assert.Equal(40m, redove[0].Oborot);
    }

    // --- Групиране -------------------------------------------------------------

    /// <summary>
    /// Няколко дни от една седмица се СЪБИРАТ в една кофа — инак седмичната
    /// графика би имала по няколко точки за една седмица.
    /// </summary>
    [Fact]
    public void Dnite_ot_edna_sedmica_se_sabirat()
    {
        var redove = SalesBuckets.Popalni(
            Period(21, 27),
            ReportGrouping.Sedmica,
            [Red(21, 100m, 1), Red(23, 50m, 2), Red(27, 25m, 1)]);

        Assert.Single(redove);
        Assert.Equal(new DateOnly(2026, 12, 21), redove[0].Kofa);
        Assert.Equal(175m, redove[0].Oborot);
        Assert.Equal(4, redove[0].Porachki);
    }

    /// <summary>
    /// Седмица, която започва ПРЕДИ периода, остава със своя понеделник: инак
    /// две съседни графики биха показали една седмица на различни места.
    /// </summary>
    [Fact]
    public void Parvata_sedmica_se_svezhda_nazad_do_ponedelnika_si()
    {
        var redove = SalesBuckets.Popalni(
            Period(23, 28),
            ReportGrouping.Sedmica,
            [Red(23, 100m)]);

        Assert.Equal(2, redove.Count);
        Assert.Equal(new DateOnly(2026, 12, 21), redove[0].Kofa);
        Assert.Equal(new DateOnly(2026, 12, 28), redove[1].Kofa);
    }

    [Fact]
    public void Mesechnoto_grupirane_svezhda_do_parvi()
    {
        var period = new Period(new DateOnly(2026, 11, 15), new DateOnly(2027, 1, 10));

        var redove = SalesBuckets.Popalni(
            period,
            ReportGrouping.Mesec,
            [
                new SalesBucket(new DateOnly(2026, 11, 20), 100m, 1),
                new SalesBucket(new DateOnly(2027, 1, 5), 70m, 1),
            ]);

        Assert.Equal(3, redove.Count);
        Assert.Equal(new DateOnly(2026, 11, 1), redove[0].Kofa);
        Assert.Equal(new DateOnly(2026, 12, 1), redove[1].Kofa);
        Assert.Equal(new DateOnly(2027, 1, 1), redove[2].Kofa);
        Assert.Equal(0m, redove[1].Oborot);
    }

    /// <summary>Февруари е мястото, където попълването по месеци се чупи.</summary>
    [Fact]
    public void Mesechnoto_grupirane_minava_prez_fevruari()
    {
        var period = new Period(new DateOnly(2027, 1, 1), new DateOnly(2027, 3, 31));

        var redove = SalesBuckets.Popalni(period, ReportGrouping.Mesec, []);

        Assert.Equal(3, redove.Count);
        Assert.Equal(new DateOnly(2027, 2, 1), redove[1].Kofa);
    }

    [Fact]
    public void Nepoznato_grupirane_se_chete_kato_dnevno()
    {
        var redove = SalesBuckets.Popalni(Period(21, 23), "izmisleno", [Red(22, 10m)]);

        Assert.Equal(3, redove.Count);
    }

    // --- Върхът ----------------------------------------------------------------

    [Fact]
    public void Vrahat_e_nay_visokiyat_oborot()
    {
        var vrah = SalesBuckets.Vrah([Red(21, 100m), Red(22, 250m), Red(23, 70m)]);

        Assert.Equal(250m, vrah);
    }

    /// <summary>
    /// Празният ред дава нула, а не изключение: графика, чийто мащаб е нула,
    /// дели на нула при първото пресмятане на височина — затова рисувачът пита
    /// върха, преди да дели.
    /// </summary>
    [Fact]
    public void Prazniyat_red_dava_nula_vrah()
    {
        Assert.Equal(0m, SalesBuckets.Vrah([]));
    }

    [Fact]
    public void Samo_nuli_davat_nula_vrah()
    {
        Assert.Equal(0m, SalesBuckets.Vrah([Red(21, 0m), Red(22, 0m)]));
    }
}
