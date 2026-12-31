using Pero.Domain.Orders;
using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Кофите на „Приходи“ (задача „Анализи → Приходи“, 2.3) с контролните
/// поръчки от 3.1, сведени до домейна: отказаната и тази в кошчето не стигат
/// дотук (изразът е в <see cref="RevenueOrders.ZaPrihodi"/>).
/// </summary>
public class RevenuePointsTests
{
    private static DateTimeOffset Utc(int g, int m, int d, int h, int min = 0) =>
        new(g, m, d, h, min, 0, TimeSpan.Zero);

    private static RevenueLine Porachka(
        DateTimeOffset moment,
        decimal otstapka,
        decimal dostavka,
        decimal dds,
        bool varnata,
        params decimal[] redove) =>
        new(moment, RevenueSplit.Smetni(
            otstapka,
            redove.Select(stoynost => new NetLineInput(Guid.CreateVersion7(), stoynost, dds)).ToList(),
            dostavka,
            dds,
            varnata));

    /// <summary>К1–К9 без К4 (отказана) и К6 (кошче), Л1–Л3, М1–М3.</summary>
    private static readonly RevenueLine[] Kontrolni =
    [
        Porachka(Utc(2021, 12, 1, 21, 30), 0m, 4.90m, 0.20m, false, 100.00m),                // К1
        Porachka(Utc(2021, 12, 1, 22, 30), 0m, 0m, 0.20m, false, 200.00m),                   // К2
        Porachka(Utc(2021, 12, 10, 10), 20.00m, 4.90m, 0.20m, false, 100.00m, 30.00m, 49.99m), // К3
        Porachka(Utc(2021, 12, 11, 12), 5.00m, 4.90m, 0.20m, true, 50.00m),                  // К5
        Porachka(Utc(2021, 12, 15, 9), 0m, 2.50m, 0.09m, false, 99.98m),                     // К7
        Porachka(Utc(2021, 12, 30, 21, 59), 0m, 4.90m, 0.20m, false, 10.00m),                // К8
        Porachka(Utc(2021, 12, 30, 22, 0), 0m, 4.90m, 0.20m, false, 70.00m),                 // К9
        Porachka(Utc(2020, 12, 2, 10), 0m, 4.90m, 0.20m, false, 90.00m),                     // Л1
        Porachka(Utc(2020, 12, 30, 21, 59), 0m, 0m, 0.20m, false, 40.00m),                   // Л2
        Porachka(Utc(2020, 12, 30, 22, 0), 0m, 0m, 0.20m, false, 90.00m),                    // Л3
        Porachka(Utc(2021, 11, 30, 21, 59), 0m, 0m, 0.20m, false, 49.99m),                   // М1
        Porachka(Utc(2021, 11, 30, 22, 0), 0m, 0m, 0.20m, false, 149.97m),                   // М2
        Porachka(Utc(2021, 11, 5, 10), 0m, 4.90m, 0.20m, true, 200.00m),                     // М3
    ];

    private static readonly Period Dekemvri = new(new DateOnly(2021, 12, 1), new DateOnly(2021, 12, 30));

    private static RevenueSums S(int porachki, decimal brutni, decimal varnati, decimal otstapki, decimal chisti, decimal dds, decimal dostavka, decimal obshto) =>
        new(brutni, varnati, otstapki, chisti, dds, dostavka, obshto, porachki);

    [Fact]
    public void Dnite_na_dekemvri_2021()
    {
        var tochki = RevenuePoints.Postroy(Dekemvri, ReportGrouping.Den, Kontrolni);

        Assert.Equal(30, tochki.Count);

        var poDen = tochki.ToDictionary(tochka => tochka.Nachalo.Day, tochka => tochka.Sumi);

        Assert.Equal(S(2, 208.31m, 0m, 0m, 208.31m, 42.48m, 4.08m, 254.87m), poDen[1]);
        Assert.Equal(S(1, 166.67m, 0m, 0m, 166.67m, 33.33m, 0m, 200.00m), poDen[2]);
        Assert.Equal(S(1, 149.99m, 0m, 16.65m, 133.34m, 27.47m, 4.08m, 164.89m), poDen[10]);
        Assert.Equal(S(0, 41.67m, 37.50m, 4.17m, 0m, 0m, 0m, 0m), poDen[11]);
        Assert.Equal(S(1, 91.72m, 0m, 0m, 91.72m, 8.47m, 2.29m, 102.48m), poDen[15]);
        Assert.Equal(S(1, 8.33m, 0m, 0m, 8.33m, 2.49m, 4.08m, 14.90m), poDen[30]);

        var ostanalite = tochki.Where(tochka => tochka.Nachalo.Day is not (1 or 2 or 10 or 11 or 15 or 30)).ToList();

        Assert.Equal(24, ostanalite.Count);
        Assert.All(ostanalite, tochka => Assert.Equal(RevenueSums.Nula, tochka.Sumi));

        Assert.Equal(
            S(6, 666.69m, 37.50m, 20.82m, 608.37m, 114.24m, 14.53m, 737.14m),
            RevenueSums.Sbor(tochki.Select(tochka => tochka.Sumi)));
    }

    [Fact]
    public void Predhodnata_godina_i_predhodniyat_period()
    {
        var godina = RevenuePoints.Postroy(
            new Period(new DateOnly(2020, 12, 1), new DateOnly(2020, 12, 30)),
            ReportGrouping.Den,
            Kontrolni);
        var period = RevenuePoints.Postroy(
            ReportPeriod.Predishniyat(Dekemvri),
            ReportGrouping.Den,
            Kontrolni);

        Assert.Equal(S(2, 108.33m, 0m, 0m, 108.33m, 22.49m, 4.08m, 134.90m), RevenueSums.Sbor(godina.Select(tochka => tochka.Sumi)));
        Assert.Equal(S(1, 208.33m, 166.67m, 0m, 41.66m, 8.33m, 0m, 49.99m), RevenueSums.Sbor(period.Select(tochka => tochka.Sumi)));
    }

    [Fact]
    public void Sedmicite_sa_izryazani_do_perioda()
    {
        var tochki = RevenuePoints.Postroy(Dekemvri, ReportGrouping.Sedmica, Kontrolni);

        Assert.Equal(
            [(374.98m, 454.87m), (133.34m, 164.89m), (91.72m, 102.48m), (0m, 0m), (8.33m, 14.90m)],
            tochki.Select(tochka => (tochka.Sumi.Net, tochka.Sumi.Total)));
        Assert.Equal((191.66m, 37.50m, 20.82m), (tochki[1].Sumi.Gross, tochki[1].Sumi.Returns, tochki[1].Sumi.Coupons));
        Assert.Equal((new DateOnly(2021, 12, 1), new DateOnly(2021, 12, 5)), (tochki[0].Nachalo, tochki[0].Kray));
        Assert.Equal((new DateOnly(2021, 12, 27), new DateOnly(2021, 12, 30)), (tochki[^1].Nachalo, tochki[^1].Kray));
    }

    [Fact]
    public void Edin_den_e_24_chasa_i_vsichko_e_v_12()
    {
        var den = new DateOnly(2021, 12, 10);
        var tochki = RevenuePoints.Postroy(new Period(den, den), ReportGroups.Chas, Kontrolni);

        Assert.Equal(24, tochki.Count);
        Assert.Equal(Enumerable.Range(0, 24), tochki.Select(tochka => tochka.Chas!.Value));

        var palni = Assert.Single(tochki, tochka => tochka.Sumi != RevenueSums.Nula);

        Assert.Equal(12, palni.Chas);
        Assert.Equal(164.89m, palni.Sumi.Total);
    }

    [Fact]
    public void Zastapvaneto_ne_gubi_porachka()
    {
        var period = new Period(new DateOnly(2020, 12, 1), new DateOnly(2021, 12, 30));
        var tochki = RevenuePoints.Postroy(period, ReportGrouping.Mesec, Kontrolni);

        Assert.Equal(
            S(10, 1058.35m, 204.17m, 20.82m, 833.36m, 160.06m, 18.61m, 1012.03m),
            RevenueSums.Sbor(tochki.Select(tochka => tochka.Sumi)));
        Assert.Equal(13, tochki.Count);
    }

    /// <summary>Месец без нито една поръчка: точки с нули, не празен списък.</summary>
    [Fact]
    public void Prazniyat_period_e_s_nuli()
    {
        var tochki = RevenuePoints.Postroy(
            new Period(new DateOnly(2022, 1, 1), new DateOnly(2022, 1, 31)),
            ReportGrouping.Den,
            Kontrolni);

        Assert.Equal(31, tochki.Count);
        Assert.All(tochki, tochka => Assert.Equal(RevenueSums.Nula, tochka.Sumi));
    }

    /// <summary>Старите точки на „Продукти“ минават през същото обхождане.</summary>
    [Fact]
    public void Edno_obhozhdane_za_dvete_spravki()
    {
        var produkti = ReportPoints.Postroy(
            Dekemvri,
            ReportGrouping.Sedmica,
            [new ReportLine(Utc(2021, 12, 10, 10), Guid.CreateVersion7(), 2, 5m)]);
        var prihodi = RevenuePoints.Postroy(Dekemvri, ReportGrouping.Sedmica, Kontrolni);

        Assert.Equal(
            produkti.Select(tochka => (tochka.Nachalo, tochka.Kray, tochka.Chas)),
            prihodi.Select(tochka => (tochka.Nachalo, tochka.Kray, tochka.Chas)));
    }

    // --- Кои поръчки (2.4) ---------------------------------------------------

    public static TheoryData<string, bool> Vsichki()
    {
        var danni = new TheoryData<string, bool>();

        foreach (var sastoyanie in OrderStatus.Vsichki)
        {
            danni.Add(sastoyanie, false);
            danni.Add(sastoyanie, true);
        }

        return danni;
    }

    [Theory]
    [MemberData(nameof(Vsichki))]
    public void Izrazat_za_prihodi_i_funkciyata_sa_edno(string sastoyanie, bool vKoshcheto)
    {
        var porachka = new Order
        {
            Status = sastoyanie,
            TrashedAt = vKoshcheto ? DateTimeOffset.UtcNow : null,
        };

        var ochakvano = !vKoshcheto && sastoyanie != OrderStatus.Otkazana;

        Assert.Equal(ochakvano, RevenueOrders.ZaPrihodi.Compile()(porachka));
        Assert.Equal(ochakvano, RevenueOrders.ZaPrihodiBroi(porachka.Status, porachka.TrashedAt));
    }

    [Fact]
    public void Varnata_e_samo_sastoyanieto_varnata()
    {
        Assert.Equal(
            [OrderStatus.Vrasteno],
            OrderStatus.Vsichki.Where(RevenueOrders.EVarnata));

        // „Върнати пари“ в плащането не прави поръчката върната (Р261).
        Assert.False(RevenueOrders.EVarnata(PaymentStatus.Vrasteno));
    }
}
