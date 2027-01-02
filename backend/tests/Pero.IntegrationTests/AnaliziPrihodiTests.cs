using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Common.Interfaces;
using Pero.Application.Reports;
using Pero.Domain.Common;
using Pero.Domain.Orders;
using Pero.Domain.Reports;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// „Анализи → Приходи“ по HTTP (задача „Анализи → Приходи“, Етап 3) с
/// контролните поръчки от 3.1 в 2021 г.
/// </summary>
[Collection(ApiCollection.Ime)]
public class AnaliziPrihodiTests
{
    private const string Dekemvri = "preset=custom&from=2021-12-01&to=2021-12-30";

    private readonly PeroApiFactory _fabrika;

    public AnaliziPrihodiTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Достъп ----------------------------------------------------------------

    [Fact]
    public async Task Bez_vhod_e_401_a_za_redaktor_403()
    {
        var gost = await _fabrika.KlientAsync();

        using (var otgovor = await gost.GetAsync("/api/reports/revenue"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
        }

        var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);

        using (var otgovor = await redaktor.GetAsync("/api/reports/revenue"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);
        }

        var upravitel = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        using (var otgovor = await upravitel.GetAsync("/api/reports/revenue"))
        {
            Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        }
    }

    // --- Контролните поръчки (3.1) -----------------------------------------

    private static RevenuePointDto Red(int den, int porachki, decimal brutni, decimal varnati, decimal otstapki, decimal chisti, decimal dds, decimal dostavka, decimal obshto)
    {
        var data = new DateOnly(2021, 12, den);

        return new RevenuePointDto(data, data, null, porachki, brutni, varnati, otstapki, chisti, dds, dostavka, obshto);
    }

    [Fact]
    public async Task Dnite_i_sborat_za_dekemvri_2021()
    {
        var admin = await AdminSScenaAsync();

        var spravka = await SpravkaAsync(admin, Dekemvri);

        Assert.Equal(new ReportRange(new DateOnly(2021, 12, 1), new DateOnly(2021, 12, 30)), spravka.Period);
        Assert.Equal(ReportGrouping.Den, spravka.Group);
        Assert.Equal(["day", "week"], spravka.AllowedGroups);
        Assert.Equal(30, spravka.Points.Count);

        var poDen = spravka.Points.ToDictionary(tochka => tochka.Start.Day);

        Assert.Equal(Red(1, 2, 208.31m, 0m, 0m, 208.31m, 42.48m, 4.08m, 254.87m), poDen[1]);
        Assert.Equal(Red(2, 1, 166.67m, 0m, 0m, 166.67m, 33.33m, 0m, 200.00m), poDen[2]);
        Assert.Equal(Red(10, 1, 149.99m, 0m, 16.65m, 133.34m, 27.47m, 4.08m, 164.89m), poDen[10]);
        Assert.Equal(Red(11, 0, 41.67m, 37.50m, 4.17m, 0m, 0m, 0m, 0m), poDen[11]);
        Assert.Equal(Red(15, 1, 91.72m, 0m, 0m, 91.72m, 8.47m, 2.29m, 102.48m), poDen[15]);
        Assert.Equal(Red(30, 1, 8.33m, 0m, 0m, 8.33m, 2.49m, 4.08m, 14.90m), poDen[30]);

        var ostanalite = spravka.Points.Where(tochka => tochka.Start.Day is not (1 or 2 or 10 or 11 or 15 or 30)).ToList();

        Assert.Equal(24, ostanalite.Count);
        Assert.All(ostanalite, tochka => Assert.Equal(Red(tochka.Start.Day, 0, 0m, 0m, 0m, 0m, 0m, 0m, 0m), tochka));

        Assert.Equal(new RevenueTotals(30, 6, 666.69m, 37.50m, 20.82m, 608.37m, 114.24m, 14.53m, 737.14m), spravka.Totals);

        // Картата = сборът на точките = сборният ред.
        Assert.Equal(spravka.Totals.Net, spravka.Cards.Net.Value);
        Assert.Equal(spravka.Totals.Total, spravka.Cards.Total.Value);
        Assert.Equal(spravka.Totals.Gross, spravka.Points.Sum(tochka => tochka.Gross));
        Assert.Equal(spravka.Totals.Orders, spravka.Points.Sum(tochka => tochka.Orders));
    }

    [Fact]
    public async Task Kartite_sreshtu_predhodna_godina()
    {
        var admin = await AdminSScenaAsync();

        var spravka = await SpravkaAsync(admin, $"{Dekemvri}&compare=year");
        var k = spravka.Cards;

        Assert.Equal(new ReportRange(new DateOnly(2020, 12, 1), new DateOnly(2020, 12, 30)), spravka.Comparison);
        Assert.Equal(new ReportCard(666.69m, 108.33m, TrendKind.Nagore, 515), k.Gross);
        Assert.Equal(new ReportCard(37.50m, 0m, TrendKind.Novo, null), k.Returns);
        Assert.Equal(new ReportCard(20.82m, 0m, TrendKind.Novo, null), k.Coupons);
        Assert.Equal(new ReportCard(608.37m, 108.33m, TrendKind.Nagore, 462), k.Net);
        Assert.Equal(new ReportCard(114.24m, 22.49m, TrendKind.Nagore, 408), k.Vat);
        Assert.Equal(new ReportCard(14.53m, 4.08m, TrendKind.Nagore, 256), k.Shipping);
        Assert.Equal(new ReportCard(737.14m, 134.90m, TrendKind.Nagore, 446), k.Total);

        // „Поръчки“ няма карта: за сравнението е сборът на точките му.
        Assert.Equal(2, spravka.ComparisonPoints.Sum(tochka => tochka.Orders));
        Assert.Equal(30, spravka.ComparisonPoints.Count);
    }

    [Fact]
    public async Task Kartite_sreshtu_predhoden_period()
    {
        var admin = await AdminSScenaAsync();

        var spravka = await SpravkaAsync(admin, $"{Dekemvri}&compare=period");
        var k = spravka.Cards;

        Assert.Equal(new ReportRange(new DateOnly(2021, 11, 1), new DateOnly(2021, 11, 30)), spravka.Comparison);
        Assert.Equal(new ReportCard(666.69m, 208.33m, TrendKind.Nagore, 220), k.Gross);
        Assert.Equal(new ReportCard(37.50m, 166.67m, TrendKind.Nadolu, -78), k.Returns);
        Assert.Equal(new ReportCard(20.82m, 0m, TrendKind.Novo, null), k.Coupons);
        Assert.Equal(new ReportCard(608.37m, 41.66m, TrendKind.Nagore, 1360), k.Net);
        Assert.Equal(new ReportCard(114.24m, 8.33m, TrendKind.Nagore, 1271), k.Vat);
        Assert.Equal(new ReportCard(14.53m, 0m, TrendKind.Novo, null), k.Shipping);
        Assert.Equal(new ReportCard(737.14m, 49.99m, TrendKind.Nagore, 1375), k.Total);
        Assert.Equal(1, spravka.ComparisonPoints.Sum(tochka => tochka.Orders));
    }

    [Fact]
    public async Task Po_sedmici()
    {
        var admin = await AdminSScenaAsync();

        var spravka = await SpravkaAsync(admin, $"{Dekemvri}&group=week");

        Assert.Equal(ReportGrouping.Sedmica, spravka.Group);
        Assert.Equal(
            [(374.98m, 454.87m), (133.34m, 164.89m), (91.72m, 102.48m), (0m, 0m), (8.33m, 14.90m)],
            spravka.Points.Select(tochka => (tochka.Net, tochka.Total)));
        Assert.Equal((191.66m, 37.50m, 20.82m), (spravka.Points[1].Gross, spravka.Points[1].Returns, spravka.Points[1].Coupons));
        Assert.Equal((new DateOnly(2021, 12, 1), new DateOnly(2021, 12, 5)), (spravka.Points[0].Start, spravka.Points[0].End));
        Assert.Equal(5, spravka.Totals.Rows);
    }

    [Fact]
    public async Task Edin_den_e_po_chas()
    {
        var admin = await AdminSScenaAsync();

        var spravka = await SpravkaAsync(admin, "preset=custom&from=2021-12-10&to=2021-12-10&group=day");

        Assert.Equal(ReportGroups.Chas, spravka.Group);
        Assert.Equal(24, spravka.Points.Count);

        var chas12 = Assert.Single(spravka.Points, tochka => tochka.Gross > 0);

        Assert.Equal(12, chas12.Hour);
        Assert.Equal((1, 164.89m), (chas12.Orders, chas12.Total));
    }

    /// <summary>
    /// 395 дни с „Предходна година“: периодът и сравнението се застъпват, а Л1
    /// и Л2 са и в двете. „Или-или“ би ги изгубило от едното.
    /// </summary>
    [Fact]
    public async Task Zastapvaneto_ne_gubi_porachka()
    {
        var admin = await AdminSScenaAsync();

        var spravka = await SpravkaAsync(admin, "preset=custom&from=2020-12-01&to=2021-12-30&compare=year");

        Assert.Equal(new RevenueTotals(spravka.Points.Count, 10, 1058.35m, 204.17m, 20.82m, 833.36m, 160.06m, 18.61m, 1012.03m), spravka.Totals);
        Assert.Equal(2, spravka.ComparisonPoints.Sum(tochka => tochka.Orders));
        Assert.Equal(108.33m, spravka.Cards.Net.Previous);
        Assert.Equal(134.90m, spravka.Cards.Total.Previous);
    }

    /// <summary>Денят на връщането (08.01.2022) не носи нищо: върнатата е в деня на поръчката (Р264).</summary>
    [Fact]
    public async Task Denyat_na_vrashtaneto_ne_dava_nishto()
    {
        var admin = await AdminSScenaAsync();

        var spravka = await SpravkaAsync(admin, "preset=custom&from=2022-01-01&to=2022-01-31");

        Assert.Equal(0m, spravka.Totals.Returns);
        Assert.Equal(0m, spravka.Totals.Gross);
        Assert.Equal(31, spravka.Points.Count);
    }

    /// <summary>
    /// „Общо продажби“ за 2021 = сборът на `Order.Total` на невърнатите,
    /// неотказаните и извън кошчето контролни поръчки в 2021 (по българско
    /// време К9 е на 31.12.2021, а М1–М2 — в ноември).
    /// </summary>
    [Fact]
    public async Task Obshtoto_za_2021_e_platenoto()
    {
        var admin = await AdminSScenaAsync();
        var scena = await PrihodiScenata.VzemiAsync(_fabrika);

        var spravka = await SpravkaAsync(admin, "preset=custom&from=2021-01-01&to=2021-12-31");

        var platenoto = new[] { "K1", "K2", "K3", "K7", "K8", "K9", "M1", "M2" }.Sum(ime => scena.Totali[ime]);

        Assert.Equal(platenoto, spravka.Totals.Total);
        Assert.Equal(8, spravka.Totals.Orders);
        Assert.Equal(spravka.Totals.Net + spravka.Totals.Vat + spravka.Totals.Shipping, spravka.Totals.Total);
        Assert.Equal(spravka.Totals.Gross - spravka.Totals.Returns - spravka.Totals.Coupons, spravka.Totals.Net);
    }

    // --- Две години и „От началото“ (задача „Анализи → От началото“, Етап 1) ---

    /// <summary>731 дни: досега отказ, сега минава с новия таван от 10 години.</summary>
    private const string DveGodini = "preset=custom&from=2020-01-01&to=2021-12-31";

    private static RevenuePointDto Mesec(int godina, int mesec, int porachki, decimal brutni, decimal varnati, decimal otstapki, decimal chisti, decimal dds, decimal dostavka, decimal obshto)
    {
        var nachalo = new DateOnly(godina, mesec, 1);

        return new RevenuePointDto(nachalo, nachalo.AddMonths(1).AddDays(-1), null, porachki, brutni, varnati, otstapki, chisti, dds, dostavka, obshto);
    }

    /// <summary>Контролната таблица от Етап 1 — до стотинка, месец по месец, и предходната година.</summary>
    [Fact]
    public async Task Dve_godini_po_meseci_sreshtu_predhodna_godina()
    {
        var admin = await AdminSScenaAsync();

        var spravka = await SpravkaAsync(admin, DveGodini);

        Assert.Equal(new ReportRange(new DateOnly(2020, 1, 1), new DateOnly(2021, 12, 31)), spravka.Period);
        Assert.Equal(new ReportRange(new DateOnly(2019, 1, 1), new DateOnly(2020, 12, 31)), spravka.Comparison);
        Assert.Equal(ReportGrouping.Mesec, spravka.Group);
        Assert.Equal(["week", "month"], spravka.AllowedGroups);
        Assert.Equal(24, spravka.Points.Count);

        var poMesec = spravka.Points.ToDictionary(tochka => (tochka.Start.Year, tochka.Start.Month));

        Assert.Equal(Mesec(2020, 12, 3, 183.33m, 0m, 0m, 183.33m, 37.49m, 4.08m, 224.90m), poMesec[(2020, 12)]);
        Assert.Equal(Mesec(2021, 11, 1, 208.33m, 166.67m, 0m, 41.66m, 8.33m, 0m, 49.99m), poMesec[(2021, 11)]);
        Assert.Equal(Mesec(2021, 12, 7, 725.02m, 37.50m, 20.82m, 666.70m, 126.73m, 18.61m, 812.04m), poMesec[(2021, 12)]);

        var ostanalite = spravka.Points
            .Where(tochka => (tochka.Start.Year, tochka.Start.Month) is not ((2020, 12) or (2021, 11) or (2021, 12)))
            .ToList();

        Assert.Equal(21, ostanalite.Count);
        Assert.All(ostanalite, tochka => Assert.Equal(Mesec(tochka.Start.Year, tochka.Start.Month, 0, 0m, 0m, 0m, 0m, 0m, 0m, 0m), tochka));

        Assert.Equal(new RevenueTotals(24, 11, 1116.68m, 204.17m, 20.82m, 891.69m, 172.55m, 22.69m, 1086.93m), spravka.Totals);

        var k = spravka.Cards;

        Assert.Equal((1116.68m, 183.33m), (k.Gross.Value, k.Gross.Previous));
        Assert.Equal((204.17m, 0m), (k.Returns.Value, k.Returns.Previous));
        Assert.Equal((20.82m, 0m), (k.Coupons.Value, k.Coupons.Previous));
        Assert.Equal((891.69m, 183.33m), (k.Net.Value, k.Net.Previous));
        Assert.Equal((172.55m, 37.49m), (k.Vat.Value, k.Vat.Previous));
        Assert.Equal((22.69m, 4.08m), (k.Shipping.Value, k.Shipping.Previous));
        Assert.Equal((1086.93m, 224.90m), (k.Total.Value, k.Total.Previous));
        Assert.Equal(3, spravka.ComparisonPoints.Sum(tochka => tochka.Orders));

        // Поискано „По ден“ над 366 дни: екранът тихо дава месеци (`ReportGroups.Izberi`).
        var poDen = await SpravkaAsync(admin, $"{DveGodini}&group=day");

        Assert.Equal(ReportGrouping.Mesec, poDen.Group);
        Assert.Equal(spravka.Points, poDen.Points);
    }

    /// <summary>
    /// „От началото“: от деня на първата поръчка по правилото на „Приходи“ до днес,
    /// без сравнение — картите без процент, сравнението празно, а сборът е
    /// сборът на точките.
    /// </summary>
    [Theory]
    [InlineData("year")]
    [InlineData("period")]
    public async Task Ot_nachaloto_e_ot_parvata_porachka_do_dnes_bez_sravnenie(string sravnenie)
    {
        var admin = await AdminSScenaAsync();
        var nachalo = await NachaloOtBazataAsync();

        var spravka = await SpravkaAsync(admin, $"preset=all&compare={sravnenie}");

        Assert.True(nachalo <= new DateOnly(2020, 12, 2), $"Началото е {nachalo}.");
        Assert.Equal(new ReportRange(nachalo, ShopTime.DateOf(DateTimeOffset.UtcNow)), spravka.Period);
        Assert.Equal(spravka.Period.To, spravka.Today);
        Assert.Null(spravka.Comparison);
        Assert.Empty(spravka.ComparisonPoints);

        var k = spravka.Cards;

        Assert.All(
            new[] { k.Gross, k.Returns, k.Coupons, k.Net, k.Vat, k.Shipping, k.Total },
            karta =>
            {
                Assert.Equal(0m, karta.Previous);
                Assert.Equal(TrendKind.Nikakvo, karta.Trend);
                Assert.Null(karta.Percent);
            });

        var t = spravka.Totals;
        var tochki = spravka.Points;

        Assert.Equal(tochki.Count, t.Rows);
        Assert.Equal(tochki.Sum(tochka => tochka.Orders), t.Orders);
        Assert.Equal(tochki.Sum(tochka => tochka.Gross), t.Gross);
        Assert.Equal(tochki.Sum(tochka => tochka.Returns), t.Returns);
        Assert.Equal(tochki.Sum(tochka => tochka.Coupons), t.Coupons);
        Assert.Equal(tochki.Sum(tochka => tochka.Net), t.Net);
        Assert.Equal(tochki.Sum(tochka => tochka.Vat), t.Vat);
        Assert.Equal(tochki.Sum(tochka => tochka.Shipping), t.Shipping);
        Assert.Equal(tochki.Sum(tochka => tochka.Total), t.Total);
        Assert.Equal((t.Gross, t.Net, t.Total), (k.Gross.Value, k.Net.Value, k.Total.Value));
    }

    /// <summary>
    /// Отказана поръчка, поръчка в кошчето и поръчка без редове преди всички
    /// други не местят началото — нито в „Приходи“, нито в „Продукти“.
    /// Тестът ги маха накрая: базата е обща.
    /// </summary>
    [Fact]
    public async Task Otkazana_v_koshcheto_i_bez_redove_ne_mestyat_nachaloto()
    {
        var admin = await AdminSScenaAsync();
        var scena = await PrihodiScenata.VzemiAsync(_fabrika);
        var predi = (await SpravkaAsync(admin, "preset=all")).Period.From;

        Assert.True(predi > new DateOnly(2019, 6, 17), $"Началото е {predi}: тестът не би хванал нищо.");

        var variant = await _fabrika.VariantNaAsync(scena.A);
        var pusk = Guid.NewGuid().ToString("N")[..8];
        var idta = new List<Guid>();

        async Task Dobavi(string ime, int den, string sastoyanie, bool vKoshcheto, bool sRed)
        {
            var id = Guid.CreateVersion7();
            var moment = new DateTimeOffset(2019, 6, den, 10, 0, 0, TimeSpan.Zero);

            idta.Add(id);

            await _fabrika.VBazataAsync(async baza =>
            {
                baza.Orders.Add(new Order
                {
                    Id = id,
                    Number = $"PR19-{pusk}-{ime}",
                    AccessToken = Guid.NewGuid().ToString("N"),
                    Status = sastoyanie,
                    Email = "prihodi@pero.test",
                    CustomerName = "Приходи Тестов",
                    Phone = "0888000000",
                    Subtotal = sRed ? 100.00m : 0m,
                    Discount = 0m,
                    ShippingCost = 0m,
                    Total = sRed ? 100.00m : 0m,
                    VatRate = 0.20m,
                    Items = sRed
                        ?
                        [
                            new OrderItem
                            {
                                Id = Guid.CreateVersion7(),
                                ProductId = scena.A,
                                ProductVariantId = variant,
                                ProductName = "Приходна писалка А",
                                Sku = "PR21-A",
                                Quantity = 1,
                                UnitPrice = 100.00m,
                                LineTotal = 100.00m,
                                VatRate = 0.20m,
                            },
                        ]
                        : [],
                });

                await baza.SaveChangesAsync();

                return await baza.Orders
                    .Where(red => red.Id == id)
                    .ExecuteUpdateAsync(red => red
                        .SetProperty(pole => pole.CreatedAt, moment)
                        .SetProperty(pole => pole.TrashedAt, vKoshcheto ? moment : null));
            });
        }

        try
        {
            await Dobavi("O1", 15, OrderStatus.Otkazana, vKoshcheto: false, sRed: true);
            await Dobavi("O2", 16, OrderStatus.Nova, vKoshcheto: true, sRed: true);
            await Dobavi("O3", 17, OrderStatus.Nova, vKoshcheto: false, sRed: false);

            var prihodi = await SpravkaAsync(admin, "preset=all");

            using var otgovorProdukti = await admin.GetAsync("/api/reports/products/summary?preset=all");

            Assert.Equal(HttpStatusCode.OK, otgovorProdukti.StatusCode);

            var produkti = (await otgovorProdukti.Content.ReadFromJsonAsync<ProductReportSummary>())!;

            Assert.Equal(predi, prihodi.Period.From);
            Assert.Equal(predi, produkti.Period.From);
            Assert.Equal(predi, await NachaloOtBazataAsync());
        }
        finally
        {
            await _fabrika.VBazataAsync(async baza =>
            {
                await baza.OrderItems.Where(red => idta.Contains(red.OrderId)).ExecuteDeleteAsync();

                return await baza.Orders.Where(red => idta.Contains(red.Id)).ExecuteDeleteAsync();
            });
        }
    }

    /// <summary>
    /// Първата поръчка по правилото от решение 1 — без отказаните и кошчето, с
    /// върнатите, с поне един ред — като български ден. Тестът си я чете сам.
    /// </summary>
    private Task<DateOnly> NachaloOtBazataAsync() =>
        _fabrika.VBazataAsync(async baza => ShopTime.DateOf(await baza.Orders
            .Where(RevenueOrders.ZaPrihodi)
            .Where(porachka => porachka.Items.Any())
            .MinAsync(porachka => porachka.CreatedAt)));

    // --- Сверка с „Продукти“ (3.2) -------------------------------------------

    public static TheoryData<string, string> PeriodiISravneniya()
    {
        var danni = new TheoryData<string, string>();

        foreach (var preset in ReportPreset.Vsichki.Where(kod => kod != ReportPreset.Personalen))
        {
            danni.Add($"preset={preset}", "year");
            danni.Add($"preset={preset}", "period");
        }

        danni.Add(Dekemvri, "year");
        danni.Add(Dekemvri, "period");
        danni.Add("preset=custom&from=2021-01-01&to=2021-12-31", "year");
        danni.Add("preset=custom&from=2021-01-01&to=2021-12-31", "period");

        return danni;
    }

    /// <summary>
    /// „Чисти продажби“ и „Поръчки“ са едни и същи числа в „Продукти“ и
    /// „Приходи“, за периода и за сравнението. Точни числа не трябват, затова
    /// поръчките на другите тестове не пречат.
    /// </summary>
    [Theory]
    [MemberData(nameof(PeriodiISravneniya))]
    public async Task Chistite_i_porachkite_sa_kato_v_produkti(string period, string sravnenie)
    {
        var admin = await AdminSScenaAsync();

        using var otgovorProdukti = await admin.GetAsync($"/api/reports/products/summary?{period}&compare={sravnenie}");

        Assert.Equal(HttpStatusCode.OK, otgovorProdukti.StatusCode);

        var produkti = (await otgovorProdukti.Content.ReadFromJsonAsync<ProductReportSummary>())!;
        var prihodi = await SpravkaAsync(admin, $"{period}&compare={sravnenie}");

        Assert.Equal(produkti.Period, prihodi.Period);
        Assert.Equal(produkti.Comparison, prihodi.Comparison);
        Assert.Equal(produkti.Cards.Net.Value, prihodi.Cards.Net.Value);
        Assert.Equal(produkti.Cards.Net.Previous, prihodi.Cards.Net.Previous);
        Assert.Equal(produkti.Cards.Orders.Value, prihodi.Totals.Orders);
        Assert.Equal(produkti.Cards.Orders.Previous, prihodi.ComparisonPoints.Sum(tochka => tochka.Orders));
    }

    // --- Отказите ----------------------------------------------------------------

    [Theory]
    [InlineData("preset=decade", "report.invalid_period")]
    [InlineData("preset=custom", "report.invalid_period")]
    [InlineData("preset=custom&from=2021-12-01", "report.invalid_period")]
    [InlineData("preset=custom&from=2021-12-10&to=2021-12-01", "report.invalid_period")]
    [InlineData("preset=custom&from=2010-01-01&to=2021-12-31", "report.period_too_long")]
    [InlineData("compare=decade", "report.unknown_comparison")]
    public async Task Otkazite_na_perioda_i_sravnenieto(string zapitvane, string kod)
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await OtkazAsync(admin, $"/api/reports/revenue?{zapitvane}", kod);
    }

    [Fact]
    public async Task Badesht_den_i_necheetima_data()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var utre = Pero.Domain.Common.ShopTime.DateOf(DateTimeOffset.UtcNow).AddDays(1);

        await OtkazAsync(admin, $"/api/reports/revenue?preset=custom&from=2021-12-01&to={utre:yyyy-MM-dd}", "report.invalid_period");
        await OtkazAsync(admin, "/api/reports/revenue?preset=custom&from=abc&to=2021-12-01", "validation_failed");
    }

    // --- Броят SQL заявки -----------------------------------------------------

    /// <summary>Един ден и цяла година пращат еднакъв брой заявки: една.</summary>
    [Fact]
    public async Task Brayat_sql_zayavki_e_edin_za_den_i_za_godina()
    {
        await AdminSScenaAsync();

        var den = await BroyZayavkiAsync(new RevenueReportQuery
        {
            Preset = ReportPreset.Personalen,
            From = new DateOnly(2021, 12, 10),
            To = new DateOnly(2021, 12, 10),
        });

        var godina = await BroyZayavkiAsync(new RevenueReportQuery
        {
            Preset = ReportPreset.Personalen,
            From = new DateOnly(2021, 1, 1),
            To = new DateOnly(2021, 12, 31),
            Compare = ReportComparison.Period,
        });

        Assert.Equal(1, den);
        Assert.Equal(den, godina);
    }

    /// <summary>„От началото“ пита базата и за първата поръчка: две заявки; другите — една.</summary>
    [Fact]
    public async Task Ot_nachaloto_prashta_dve_sql_zayavki()
    {
        await AdminSScenaAsync();

        var otNachaloto = await BroyZayavkiAsync(new RevenueReportQuery { Preset = ReportPreset.OtNachaloto });
        var mesec = await BroyZayavkiAsync(new RevenueReportQuery { Preset = ReportPreset.Mesec });

        Assert.Equal(2, otNachaloto);
        Assert.Equal(1, mesec);
    }

    private async Task<int> BroyZayavkiAsync(RevenueReportQuery zapitvane)
    {
        return await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var brayach = new BrayachNaZayavki();
            var vrazka = Environment.GetEnvironmentVariable("ConnectionStrings__PeroDb")!;
            var nastroyki = new DbContextOptionsBuilder<PeroDbContext>()
                .UseSqlServer(vrazka)
                .AddInterceptors(brayach)
                .Options;

            await using var baza = new PeroDbContext(
                nastroyki,
                dostavchik.GetRequiredService<IDateTime>(),
                dostavchik.GetRequiredService<ICurrentUser>());

            var usluga = new RevenueReportService(baza, dostavchik.GetRequiredService<IDateTime>());

            brayach.Broy = 0;
            var spravka = await usluga.SummaryAsync(zapitvane);

            Assert.True(spravka.Succeeded);

            return brayach.Broy;
        });
    }

    private sealed class BrayachNaZayavki : DbCommandInterceptor
    {
        public int Broy;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Broy);

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    // --- Помощни ----------------------------------------------------------------

    private async Task<HttpClient> AdminSScenaAsync()
    {
        await PrihodiScenata.VzemiAsync(_fabrika);

        return await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
    }

    private static async Task<RevenueReportSummary> SpravkaAsync(HttpClient klient, string zapitvane)
    {
        using var otgovor = await klient.GetAsync($"/api/reports/revenue?{zapitvane}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<RevenueReportSummary>())!;
    }

    private static async Task OtkazAsync(HttpClient klient, string adres, string kod)
    {
        using var otgovor = await klient.GetAsync(adres);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = (await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>())!;

        Assert.Equal(kod, problem.Code);
    }
}
