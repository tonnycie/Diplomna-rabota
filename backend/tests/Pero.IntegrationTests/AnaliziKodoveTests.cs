using Pero.Application.Reports;
using Pero.Domain.Orders;
using Pero.Domain.Reports;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// „Анализи → Кодове за отстъпка“ (задача „Анализи → четири справки“, 4.3):
/// по купона, а без него — по текста; „Намаление“ е без ДДС и с върнатите.
/// </summary>
[Collection(ApiCollection.Ime)]
public class AnaliziKodoveTests
{
    private const string Dekemvri = SpravkiScena.Dekemvri;

    private readonly PeroApiFactory _fabrika;

    public AnaliziKodoveTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    /// <summary>Критерий 7: преименуваният код (С4 е със стария текст) е един ред; кодът без купон не чупи нищо.</summary>
    [Fact]
    public async Task Redovete_i_sborat()
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await admin.VzemiAsync<CouponReportPage>($"/api/reports/coupons?{Dekemvri}");

        Assert.Equal(["SPR10", "SPRSTAR"], stranica.Items.Select(red => red.Code));

        var spr10 = stranica.Items[0];
        var sprstar = stranica.Items[1];

        Assert.Equal((2, 1, 20.00m), (spr10.Orders, spr10.Returned, spr10.Amount));
        Assert.Equal((CouponKind.Procent, 0.10m), (spr10.Kind, spr10.Value));
        Assert.Equal(new DateTimeOffset(2024, 12, 1, 0, 0, 0, TimeSpan.FromHours(2)), spr10.ValidFrom);
        Assert.Equal(new DateTimeOffset(2024, 12, 31, 0, 0, 0, TimeSpan.FromHours(2)), spr10.ValidTo);
        Assert.Equal(CouponState.Expired, spr10.State);

        Assert.Equal((1, 0, 4.17m), (sprstar.Orders, sprstar.Returned, sprstar.Amount));
        Assert.Null(sprstar.Name);
        Assert.Null(sprstar.Kind);
        Assert.Null(sprstar.Value);
        Assert.Null(sprstar.ValidFrom);
        Assert.Null(sprstar.ValidTo);
        Assert.Null(sprstar.State);

        Assert.Equal(new CouponReportTotals(2, 3, 1, 24.17m), stranica.Totals);
        Assert.NotEqual(spr10.Key, sprstar.Key);
        Assert.NotNull(s);
    }

    [Fact]
    public async Task Kartite_s_predhodna_godina()
    {
        var (admin, _) = await ScenaAsync();

        var obobshtenie = await admin.VzemiAsync<CouponReportSummary>($"/api/reports/coupons/summary?{Dekemvri}&compare=year");

        Assert.Equal(new ReportCard(3m, 1m, TrendKind.Nagore, 200), obobshtenie.Cards.Orders);
        Assert.Equal(new ReportCard(24.17m, 4.17m, TrendKind.Nagore, 480), obobshtenie.Cards.Amount);
        Assert.Equal(1, obobshtenie.Points.Sum(tochka => tochka.Returned));
        Assert.Empty(obobshtenie.Series);
    }

    [Fact]
    public async Task Izborat_po_klyuch_i_sravnenieto()
    {
        var (admin, _) = await ScenaAsync();

        var vsichki = await admin.VzemiAsync<CouponReportPage>($"/api/reports/coupons?{Dekemvri}");
        var klyuchove = vsichki.Items.Select(red => $"keys={Uri.EscapeDataString(red.Key)}").ToList();

        var edin = await admin.VzemiAsync<CouponReportPage>($"/api/reports/coupons?{Dekemvri}&{klyuchove[0]}");
        var dva = await admin.VzemiAsync<CouponReportSummary>($"/api/reports/coupons/summary?{Dekemvri}&{string.Join("&", klyuchove)}");

        Assert.Equal(["SPR10"], edin.Items.Select(red => red.Code));
        Assert.Equal(new CouponReportTotals(1, 2, 1, 20.00m), edin.Totals);
        Assert.Equal(["SPR10", "SPRSTAR"], dva.Series.Select(seriya => seriya.Name));
        Assert.Equal([20.00m, 4.17m], dva.Series.Select(seriya => seriya.Amount));
        Assert.All(dva.Series, seriya => Assert.Equal(seriya.Amount, seriya.Points.Sum(tochka => tochka.Amount)));
    }

    /// <summary>Избран код, който вече не съществува, се пропуска; не остане ли нищо — празно.</summary>
    [Fact]
    public async Task Nesashtestvuvasht_klyuch_dava_prazno()
    {
        var (admin, _) = await ScenaAsync();

        var stranica = await admin.VzemiAsync<CouponReportPage>($"/api/reports/coupons?{Dekemvri}&keys=ne-e-klyuch&keys={Guid.CreateVersion7()}");

        Assert.Empty(stranica.Items);
        Assert.Equal(new CouponReportTotals(0, 0, 0, 0m), stranica.Totals);
    }

    /// <summary>Изрично избраният код излиза и с нули, щом купонът съществува.</summary>
    [Fact]
    public async Task Izbran_kod_bez_porachki_izliza_s_nuli()
    {
        var (admin, _) = await ScenaAsync();

        var dekemvri = await admin.VzemiAsync<CouponReportPage>($"/api/reports/coupons?{Dekemvri}");
        var klyuch = dekemvri.Items.Single(red => red.Code == "SPR10").Key;

        var yuni = await admin.VzemiAsync<CouponReportPage>(
            $"/api/reports/coupons?preset=custom&from=2024-06-01&to=2024-06-30&keys={Uri.EscapeDataString(klyuch)}");

        var red = Assert.Single(yuni.Items);

        Assert.Equal(("SPR10", 0, 0, 0m), (red.Code, red.Orders, red.Returned, red.Amount));
    }

    [Fact]
    public async Task Tarseneto_po_koda()
    {
        var (admin, _) = await ScenaAsync();

        var stranica = await admin.VzemiAsync<CouponReportPage>($"/api/reports/coupons?{Dekemvri}&q=star");

        Assert.Equal(["SPRSTAR"], stranica.Items.Select(red => red.Code));
    }

    [Theory]
    [InlineData("orders", false, "SPRSTAR,SPR10")]
    [InlineData("returned", true, "SPR10,SPRSTAR")]
    [InlineData("amount", false, "SPRSTAR,SPR10")]
    [InlineData("code", false, "SPR10,SPRSTAR")]
    [InlineData("code", true, "SPRSTAR,SPR10")]
    public async Task Podredbata(string pole, bool nizhodyashto, string ochakvano)
    {
        var (admin, _) = await ScenaAsync();

        var stranica = await admin.VzemiAsync<CouponReportPage>($"/api/reports/coupons?{Dekemvri}&sort={pole}&desc={nizhodyashto}");

        Assert.Equal(ochakvano.Split(','), stranica.Items.Select(red => red.Code));
    }

    [Fact]
    public async Task Nad_pet_e_otkaz()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var shest = string.Join("&", Enumerable.Range(0, 6).Select(index => $"keys=k{index}"));

        var problem = await admin.OtkazAsync($"/api/reports/coupons/summary?{shest}", "report.too_many_coupons");

        Assert.Equal("Сравняват се до 5 кода.", problem.Title);
        await admin.OtkazAsync($"/api/reports/coupons?{shest}", "report.too_many_coupons");
    }

    private async Task<(HttpClient Admin, SpravkiScena Scena)> ScenaAsync()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        return (admin, await SpravkiScenata.VzemiAsync(_fabrika));
    }
}
