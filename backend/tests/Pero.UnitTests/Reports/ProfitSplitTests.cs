using Pero.Domain.Common;
using Pero.Domain.Orders;
using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Печалбата на една поръчка (задача „… „Печалба““, 2.6) и контролната сцена.
/// </summary>
public class ProfitSplitTests
{
    private static readonly Guid Red1 = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Red2 = Guid.Parse("00000000-0000-0000-0000-000000000002");

    /// <summary>Поръчките А–Г от таблицата на заданието, с ДДС 20%.</summary>
    public static IReadOnlyList<(string Ime, DateTimeOffset Moment, string Status, ProfitSums Sumi)> Scenata()
    {
        static DateTimeOffset Den(int d) => new(2027, 3, d, 10, 0, 0, TimeSpan.Zero);

        var a = ProfitSplit.Smetni(
            0m,
            [
                new ProfitLineInput(Red1, 120.00m, 0.20m, 1, 42.00m),
                new ProfitLineInput(Red2, 24.00m, 0.20m, 2, 4.50m),
            ],
            1.99m,
            0.20m,
            varnata: false,
            kurier: 3.20m);

        var b = ProfitSplit.Smetni(
            10.00m,
            [
                new ProfitLineInput(Red1, 120.00m, 0.20m, 1, 42.00m),
                new ProfitLineInput(Red2, 30.00m, 0.20m, 1, null),
            ],
            0m,
            0.20m,
            varnata: false,
            kurier: 3.20m);

        var v = ProfitSplit.Smetni(
            0m,
            [new ProfitLineInput(Red1, 120.00m, 0.20m, 1, 42.00m)],
            1.99m,
            0.20m,
            varnata: true,
            kurier: 6.40m);

        var g = ProfitSplit.Smetni(
            0m,
            [new ProfitLineInput(Red1, 120.00m, 0.20m, 1, null)],
            1.99m,
            0.20m,
            varnata: false,
            kurier: 3.20m);

        return
        [
            ("А", Den(10), OrderStatus.Dostavena, a),
            ("Б", Den(11), OrderStatus.Dostavena, b),
            ("В", Den(12), OrderStatus.Vrasteno, v),
            ("Г", Den(13), OrderStatus.Otkazana, g),
        ];
    }

    [Fact]
    public void Poracha_A()
    {
        var a = Scenata()[0].Sumi;

        Assert.Equal(new ProfitSums(120.00m, 0m, 1.66m, 51.00m, 3.20m, 67.46m, 1, 0, 0), a);
    }

    [Fact]
    public void Poracha_B_s_kupon_i_red_bez_dostavna_cena()
    {
        var b = Scenata()[1].Sumi;

        Assert.Equal(116.66m, b.Net);
        Assert.Equal(23.33m, b.NetWithoutCost);
        Assert.Equal(0m, b.Shipping);
        Assert.Equal(42.00m, b.Cost);
        Assert.Equal(3.20m, b.Courier);
        Assert.Equal(48.13m, b.Profit);
        Assert.Equal(1, b.LinesWithoutCost);
    }

    [Fact]
    public void Varnatata_plashta_samo_kuriera()
    {
        // Стоката е обратно, а куриерът е платен — и двата пъти.
        var v = Scenata()[2].Sumi;

        Assert.Equal(new ProfitSums(0m, 0m, 0m, 0m, 6.40m, -6.40m, 0, 0, 0), v);
    }

    [Fact]
    public void Kontrolnata_scena_obshto()
    {
        var broeni = Scenata()
            .Where(red => RevenueOrders.ZaPrihodiBroi(red.Status, null))
            .Select(red => red.Sumi)
            .ToList();

        var obshto = ProfitSums.Sbor(broeni);

        Assert.Equal(3, broeni.Count);
        Assert.Equal(12.80m, obshto.Courier);
        Assert.Equal(236.66m, obshto.Net);
        Assert.Equal(23.33m, obshto.NetWithoutCost);
        Assert.Equal(1.66m, obshto.Shipping);
        Assert.Equal(93.00m, obshto.Cost);
        Assert.Equal(109.19m, obshto.Profit);
        Assert.Equal(2, obshto.Orders);
    }

    [Fact]
    public void Chistoto_i_dostavkata_sa_chislata_na_prihodi()
    {
        // „Чисти продажби“ и „Доставка“ са едно число в „Приходи“ и „Печалба“.
        var prihodi = RevenueSplit.Smetni(
            10.00m,
            [new NetLineInput(Red1, 120.00m, 0.20m), new NetLineInput(Red2, 30.00m, 0.20m)],
            0m,
            0.20m,
            varnata: false);

        var pechalba = Scenata()[1].Sumi;

        Assert.Equal(prihodi.Net, pechalba.Net);
        Assert.Equal(prihodi.Shipping, pechalba.Shipping);
        Assert.Equal(prihodi.Orders, pechalba.Orders);
    }

    [Fact]
    public void Sebestoynostta_na_reda_e_do_dva_znaka()
    {
        var sumi = ProfitSplit.Smetni(
            0m,
            [new ProfitLineInput(Red1, 30.00m, 0.20m, 3, 4.3333m)],
            0m,
            0.20m,
            varnata: false,
            kurier: null);

        // 3 × 4,3333 = 12,9999 → 13,00.
        Assert.Equal(13.00m, sumi.Cost);
        Assert.Equal(0m, sumi.Courier);
        Assert.Equal(1, sumi.OrdersWithoutCourier);
    }

    [Fact]
    public void Bez_dostavna_cena_ne_vliza_v_pechalbata()
    {
        // Иначе изглежда като 100% печалба (решение 13).
        var sumi = ProfitSplit.Smetni(
            0m,
            [new ProfitLineInput(Red1, 60.00m, 0.20m, 1, null)],
            0m,
            0.20m,
            varnata: false,
            kurier: 0m);

        Assert.Equal(50.00m, sumi.Net);
        Assert.Equal(50.00m, sumi.NetWithoutCost);
        Assert.Equal(0m, sumi.Profit);
    }

    [Fact]
    public void Pet_hilyadi_sluchayni_porachki_davat_ravenstvoto()
    {
        // Фиксирано семе: провалът се повтаря.
        var sluchay = new Random(20270102);
        var period = new Period(new DateOnly(2026, 1, 1), new DateOnly(2027, 12, 31));
        var stavki = new[] { 0.20m, 0.09m, 0m };
        var porachki = new List<ProfitLine>();

        for (var i = 0; i < 5000; i++)
        {
            var redove = Enumerable.Range(0, sluchay.Next(1, 5))
                .Select(_ =>
                {
                    var broy = sluchay.Next(1, 6);
                    var cena = sluchay.Next(1, 30000) / 100m;

                    return new ProfitLineInput(
                        Guid.NewGuid(),
                        cena * broy,
                        stavki[sluchay.Next(stavki.Length)],
                        broy,
                        sluchay.Next(4) == 0 ? null : sluchay.Next(1, 2000000) / 10000m);
                })
                .ToList();

            var sbor = redove.Sum(red => red.LineTotal);
            var otstapka = sluchay.Next(3) == 0 ? Math.Round(sbor * sluchay.Next(1, 60) / 100m, 2) : 0m;
            var dostavka = sluchay.Next(3) == 0 ? 0m : sluchay.Next(0, 1000) / 100m;
            decimal? kurier = sluchay.Next(5) == 0 ? null : sluchay.Next(0, 2000) / 100m;
            var varnata = sluchay.Next(10) == 0;
            var stavka = stavki[sluchay.Next(stavki.Length)];

            var sumi = ProfitSplit.Smetni(otstapka, redove, dostavka, stavka, varnata, kurier);

            // За поръчка.
            Assert.Equal(sumi.Net - sumi.NetWithoutCost + sumi.Shipping - sumi.Cost - sumi.Courier, sumi.Profit);

            var prihodi = RevenueSplit.Smetni(
                otstapka,
                redove.Select(red => new NetLineInput(red.Id, red.LineTotal, red.VatRate)).ToList(),
                dostavka,
                stavka,
                varnata);

            Assert.Equal(prihodi.Net, sumi.Net);
            Assert.Equal(prihodi.Shipping, sumi.Shipping);

            var moment = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
                .AddMinutes(sluchay.Next(0, 730 * 24 * 60));

            porachki.Add(new ProfitLine(moment, sumi));
        }

        foreach (var grupa in new[] { "day", "week", "month" })
        {
            var tochki = ProfitPoints.Postroy(period, grupa, porachki);

            // За кофа.
            foreach (var tochka in tochki)
            {
                var s = tochka.Sumi;

                Assert.Equal(s.Net - s.NetWithoutCost + s.Shipping - s.Cost - s.Courier, s.Profit);
            }

            // За периода: сборът на кофите е сборът на поръчките.
            var obshto = ProfitSums.Sbor(tochki.Select(tochka => tochka.Sumi));

            Assert.Equal(obshto.Net - obshto.NetWithoutCost + obshto.Shipping - obshto.Cost - obshto.Courier, obshto.Profit);
            Assert.Equal(
                ProfitSums.Sbor(porachki.Where(red => ShopTime.DateOf(red.Moment) is var den && den >= period.Ot && den <= period.Do).Select(red => red.Sumi)),
                obshto);
        }
    }
}
