using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Reports;
using Pero.Domain.Orders;
using Pero.Domain.Reports;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// „Анализи → Поръчки“ по HTTP (задача „Анализи → четири справки“, Етап 3).
/// Точните числа са на сцената в 2024 г. (<see cref="SpravkiScenata"/>): в
/// тази година няма поръчки от други тестове, затова справката без филтър по
/// продукт дава точно таблиците на заданието.
/// </summary>
[Collection(ApiCollection.Ime)]
public class AnaliziPorachkiTests
{
    private const string Dekemvri = SpravkiScena.Dekemvri;

    private readonly PeroApiFactory _fabrika;

    public AnaliziPorachkiTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Таблицата от 3.1 -----------------------------------------------------------

    [Fact]
    public async Task Redovete_na_tablicata()
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await StranicaAsync(admin, Dekemvri);

        Assert.Equal(
            ["S10", "S8", "S6", "S4", "S3", "S2", "S1"],
            stranica.Items.Select(red => Ime(s, red.OrderId)));

        var poIme = stranica.Items.ToDictionary(red => Ime(s, red.OrderId));

        Red(poIme["S10"], CustomerCategory.Returning, 3, null, 25.00m, ("Справочна писалка Б", 3));
        Red(poIme["S8"], CustomerCategory.New, 2, "SPRSTAR", 47.49m, ("Справочна писалка В", 1), ("Изтрита справочна писалка (И)", 1));
        Red(poIme["S6"], CustomerCategory.Returning, 1, null, 91.74m, ("Справочна писалка А", 1));
        Red(poIme["S4"], CustomerCategory.Regular, 2, "SPRPREDI", 44.99m, ("Справочна писалка В", 1), ("Справочна писалка Б", 1));
        Red(poIme["S3"], CustomerCategory.Returning, 2, null, 83.32m, ("Справочна писалка В", 2));
        Red(poIme["S2"], CustomerCategory.Returning, 4, "SPR10", 97.50m, ("Справочна писалка А", 1), ("Справочна писалка Б", 3));

        // С1 е „Нов“, макар днес клиентът да има три поръчки (критерий 3).
        Red(poIme["S1"], CustomerCategory.New, 1, null, 83.33m, ("Справочна писалка А", 1));

        Assert.Equal(new DateOnly(2024, 12, 5), poIme["S2"].Date);
        Assert.Equal(s.Nomera["S2"], poIme["S2"].Number);

        // С10 е в 23:59 на 30.12 по българско време; С11 — вече в 31.12.
        Assert.Equal(new DateOnly(2024, 12, 30), poIme["S10"].Date);
    }

    [Fact]
    public async Task Sborat()
    {
        var (admin, _) = await ScenaAsync();

        var stranica = await StranicaAsync(admin, Dekemvri);

        // SPR10 и SPRPREDI са един купон: два кода, не три.
        Assert.Equal(new OrderReportTotals(7, 5, 4, 15, 2, 473.37m), stranica.Totals);
        Assert.Equal(7, stranica.Total);
    }

    [Fact]
    public async Task Kartite_s_predhodna_godina()
    {
        var (admin, _) = await ScenaAsync();

        var obobshtenie = await ObobshtenieAsync(admin, $"{Dekemvri}&compare=year");

        Assert.Equal(new ReportRange(new DateOnly(2023, 12, 1), new DateOnly(2023, 12, 30)), obobshtenie.Comparison);
        Assert.Equal(new ReportCard(7m, 2m, TrendKind.Nagore, 250), obobshtenie.Cards.Orders);
        Assert.Equal(new ReportCard(473.37m, 162.48m, TrendKind.Nagore, 191), obobshtenie.Cards.Net);
        Assert.Equal(new ReportCard(67.62m, 81.24m, TrendKind.Nadolu, -17), obobshtenie.Cards.AverageNet);

        // От незакръглените 2,142… и 1,5: +43, не +40 (критерий 4).
        Assert.Equal(new ReportCard(2.1m, 1.5m, TrendKind.Nagore, 43), obobshtenie.Cards.AverageItems);
    }

    [Fact]
    public async Task Kartite_s_predhoden_period()
    {
        var (admin, _) = await ScenaAsync();

        var obobshtenie = await ObobshtenieAsync(admin, $"{Dekemvri}&compare=period");

        Assert.Equal(new ReportRange(new DateOnly(2024, 11, 1), new DateOnly(2024, 11, 30)), obobshtenie.Comparison);
        Assert.Equal(new ReportCard(7m, 1m, TrendKind.Nagore, 600), obobshtenie.Cards.Orders);
        Assert.Equal(new ReportCard(473.37m, 25.00m, TrendKind.Nagore, 1793), obobshtenie.Cards.Net);
        Assert.Equal(new ReportCard(67.62m, 25.00m, TrendKind.Nagore, 170), obobshtenie.Cards.AverageNet);
        Assert.Equal(new ReportCard(2.1m, 3.0m, TrendKind.Nadolu, -29), obobshtenie.Cards.AverageItems);
    }

    [Fact]
    public async Task Tochkite_po_dni()
    {
        var (admin, _) = await ScenaAsync();

        var obobshtenie = await ObobshtenieAsync(admin, Dekemvri);

        Assert.Equal(30, obobshtenie.Points.Count);

        var poDen = obobshtenie.Points.ToDictionary(tochka => tochka.Start.Day);

        Assert.Equal((1, 83.33m, 83.33m, 1.0m), Tochka(poDen[2]));
        Assert.Equal((2, 180.82m, 90.41m, 3.0m), Tochka(poDen[5]));
        Assert.Equal((1, 44.99m, 44.99m, 2.0m), Tochka(poDen[8]));
        Assert.Equal((1, 91.74m, 91.74m, 1.0m), Tochka(poDen[12]));
        Assert.Equal((1, 47.49m, 47.49m, 2.0m), Tochka(poDen[15]));
        Assert.Equal((1, 25.00m, 25.00m, 3.0m), Tochka(poDen[30]));

        var ostanalite = obobshtenie.Points.Where(tochka => tochka.Start.Day is not (2 or 5 or 8 or 12 or 15 or 30)).ToList();

        Assert.Equal(24, ostanalite.Count);
        Assert.All(ostanalite, tochka => Assert.Equal((0, 0m, 0m, 0m), Tochka(tochka)));
    }

    /// <summary>Седмицата е сборът ѝ, делен на поръчките ѝ — не средно от дните.</summary>
    [Fact]
    public async Task Srednata_na_sedmicata_e_ot_sbora_ne_ot_dnite()
    {
        var (admin, _) = await ScenaAsync();

        var obobshtenie = await ObobshtenieAsync(admin, $"{Dekemvri}&group=week");

        Assert.Equal(ReportGrouping.Sedmica, obobshtenie.Group);

        // 1 дек. 2024 е неделя: първата седмица е само той, без поръчки.
        Assert.Equal((new DateOnly(2024, 12, 1), new DateOnly(2024, 12, 1)), (obobshtenie.Points[0].Start, obobshtenie.Points[0].End));
        Assert.Equal((0, 0m, 0m, 0m), Tochka(obobshtenie.Points[0]));

        // 2–8 дек.: С1, С2, С3, С4 — 309,14 € и 9 бройки в 4 поръчки. Средно
        // от трите дни би било (83,33 + 90,41 + 44,99) / 3 = 72,91.
        var vtora = obobshtenie.Points[1];

        Assert.Equal((new DateOnly(2024, 12, 2), new DateOnly(2024, 12, 8)), (vtora.Start, vtora.End));
        Assert.Equal((4, 309.14m, 77.29m, 2.3m), Tochka(vtora));
    }

    [Theory]
    [InlineData("coupon", 3, 189.98, 63.33, 2.7, 1, 79.15)]
    [InlineData("new", 2, 130.82, 65.41, 1.5, 1, 83.33)]
    [InlineData("returning", 4, 297.56, 74.39, 2.5, 1, 79.15)]
    [InlineData("regular", 1, 44.99, 44.99, 2.0, 0, 0)]
    public async Task Pokazvaneto(
        string pokazvane,
        int porachki,
        double chisti,
        double sredna,
        double sredniBroyki,
        int predi,
        double chistiPredi)
    {
        var (admin, _) = await ScenaAsync();

        var obobshtenie = await ObobshtenieAsync(admin, $"{Dekemvri}&compare=year&show={pokazvane}");
        var stranica = await StranicaAsync(admin, $"{Dekemvri}&show={pokazvane}");

        Assert.Equal(porachki, obobshtenie.Cards.Orders.Value);
        Assert.Equal((decimal)chisti, obobshtenie.Cards.Net.Value);
        Assert.Equal((decimal)sredna, obobshtenie.Cards.AverageNet.Value);
        Assert.Equal((decimal)sredniBroyki, obobshtenie.Cards.AverageItems.Value);
        Assert.Equal(predi, obobshtenie.Cards.Orders.Previous);
        Assert.Equal((decimal)chistiPredi, obobshtenie.Cards.Net.Previous);

        // Филтърът важи за графиката, редовете и сбора.
        Assert.Equal(porachki, obobshtenie.Points.Sum(tochka => tochka.Orders));
        Assert.Equal(porachki, stranica.Total);
        Assert.Equal((decimal)chisti, stranica.Totals.Net);
        Assert.Equal((decimal)chisti, stranica.Items.Sum(red => red.Net));
    }

    [Fact]
    public async Task Tipat_na_klienta_v_filtara_e_kato_v_reda()
    {
        var (admin, s) = await ScenaAsync();

        var novi = await StranicaAsync(admin, $"{Dekemvri}&show=new");

        Assert.Equal(["S8", "S1"], novi.Items.Select(red => Ime(s, red.OrderId)));
        Assert.All(novi.Items, red => Assert.Equal(CustomerCategory.New, red.CustomerType));
    }

    // --- Подредбата и страниците ------------------------------------------------------

    /// <summary>
    /// При равенство по-новата поръчка е първа, в двете посоки — така две
    /// подредби с еднакви числа не разменят редовете (както в „Приходи“).
    /// </summary>
    [Theory]
    [InlineData("date", true, "S10,S8,S6,S4,S3,S2,S1")]
    [InlineData("date", false, "S1,S3,S2,S4,S6,S8,S10")]
    [InlineData("items", true, "S2,S10,S8,S4,S3,S6,S1")]
    [InlineData("items", false, "S6,S1,S8,S4,S3,S10,S2")]
    [InlineData("net", true, "S2,S6,S1,S3,S8,S4,S10")]
    [InlineData("net", false, "S10,S4,S8,S3,S1,S6,S2")]
    public async Task Podredbata(string pole, bool nizhodyashto, string ochakvano)
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await StranicaAsync(admin, $"{Dekemvri}&sort={pole}&desc={nizhodyashto}");

        Assert.Equal(ochakvano.Split(','), stranica.Items.Select(red => Ime(s, red.OrderId)));
    }

    [Fact]
    public async Task Stranicite_i_sborat_za_celiya_filtar()
    {
        var (admin, s) = await ScenaAsync();

        var vtora = await StranicaAsync(admin, $"{Dekemvri}&pageSize=3&page=2");

        Assert.Equal(["S4", "S3", "S2"], vtora.Items.Select(red => Ime(s, red.OrderId)));
        Assert.Equal(7, vtora.Total);
        Assert.Equal(473.37m, vtora.Totals.Net);
    }

    /// <summary>Картата = сборът на точките = сборът на таблицата (без средните).</summary>
    [Theory]
    [MemberData(nameof(AnaliziPrihodiTests.PeriodiISravneniya), MemberType = typeof(AnaliziPrihodiTests))]
    public async Task Kartata_tochkite_i_sborat_savpadat(string period, string sravnenie)
    {
        var (admin, _) = await ScenaAsync();

        var obobshtenie = await ObobshtenieAsync(admin, $"{period}&compare={sravnenie}");
        var stranica = await StranicaAsync(admin, $"{period}&compare={sravnenie}");

        Assert.Equal(obobshtenie.Cards.Orders.Value, obobshtenie.Points.Sum(tochka => tochka.Orders));
        Assert.Equal(obobshtenie.Cards.Net.Value, obobshtenie.Points.Sum(tochka => tochka.Net));
        Assert.Equal(obobshtenie.Cards.Orders.Value, stranica.Totals.Orders);
        Assert.Equal(obobshtenie.Cards.Net.Value, stranica.Totals.Net);
        Assert.Equal(obobshtenie.Cards.Orders.Previous, obobshtenie.ComparisonPoints.Sum(tochka => tochka.Orders));
        Assert.Equal(obobshtenie.Cards.Net.Previous, obobshtenie.ComparisonPoints.Sum(tochka => tochka.Net));
    }

    // --- Отказите ----------------------------------------------------------------------

    [Theory]
    [InlineData("/api/reports/orders/summary")]
    [InlineData("/api/reports/orders")]
    public async Task Bez_vhod_e_401_a_za_redaktor_403(string adres)
    {
        var gost = await _fabrika.KlientAsync();

        using (var otgovor = await gost.GetAsync(adres))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
        }

        var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);

        using (var otgovor = await redaktor.GetAsync(adres))
        {
            Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);
        }

        var upravitel = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        using (var otgovor = await upravitel.GetAsync(adres))
        {
            Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        }
    }

    [Theory]
    [InlineData("preset=decade", "report.invalid_period")]
    [InlineData("preset=custom&from=2024-12-10&to=2024-12-01", "report.invalid_period")]
    [InlineData("preset=custom&from=2010-01-01&to=2024-12-31", "report.period_too_long")]
    [InlineData("compare=decade", "report.unknown_comparison")]
    [InlineData("show=vip", "report.unknown_show")]
    public async Task Otkazite_na_izbora(string zapitvane, string kod)
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        foreach (var adres in new[] { "/api/reports/orders/summary", "/api/reports/orders" })
        {
            var problem = await OtkazAsync(admin, $"{adres}?{zapitvane}", kod);

            if (kod == "report.unknown_show")
            {
                Assert.StartsWith("Непознат филтър. Възможните са:", problem.Title);
            }
        }
    }

    [Theory]
    [InlineData("/api/reports/orders?sort=price", "report.unknown_sort")]
    [InlineData("/api/reports/orders?pageSize=0", "validation_failed")]
    [InlineData("/api/reports/orders?pageSize=201", "validation_failed")]
    [InlineData("/api/reports/orders?page=0", "validation_failed")]
    public async Task Otkazite_na_tablicata(string adres, string kod)
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await OtkazAsync(admin, adres, kod);
    }

    // --- Личните данни и броят заявки -------------------------------------------------

    /// <summary>Критерий 10: име, имейл и телефон няма в отговора.</summary>
    [Fact]
    public async Task Lichnite_danni_ne_izlizat()
    {
        var (admin, _) = await ScenaAsync();

        foreach (var adres in new[] { "/api/reports/orders/summary", "/api/reports/orders" })
        {
            var tekst = await admin.GetStringAsync($"{adres}?{Dekemvri}");

            Assert.DoesNotContain(SpravkiScena.Imeyl, tekst, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Справки Тестов", tekst, StringComparison.Ordinal);
            Assert.DoesNotContain("0888123456", tekst, StringComparison.Ordinal);
        }
    }

    /// <summary>Критерий 12: еднакъв брой SQL заявки за един ден и за година, с историята на клиентите.</summary>
    [Fact]
    public async Task Brayat_sql_zayavki_ne_zavisi_ot_perioda()
    {
        await ScenaAsync();

        var den = await BroyZayavkiAsync(new DateOnly(2024, 12, 5), new DateOnly(2024, 12, 5));
        var godina = await BroyZayavkiAsync(new DateOnly(2024, 1, 1), new DateOnly(2024, 12, 31));

        Assert.Equal(den, godina);
        Assert.True(godina.Tablica <= 3, $"Таблицата прати {godina.Tablica} заявки.");
    }

    private Task<(int Summary, int Tablica, int Fayl)> BroyZayavkiAsync(DateOnly ot, DateOnly doKoga) =>
        BrayachNaSql.SBrayachAsync(_fabrika, async (baza, chasovnik, brayach) =>
        {
            var usluga = new OrderReportService(baza, chasovnik);
            var zapitvane = new OrderReportQuery { Preset = ReportPreset.Personalen, From = ot, To = doKoga };

            brayach.Broy = 0;
            Assert.True((await usluga.SummaryAsync(zapitvane)).Succeeded);
            var summary = brayach.Broy;

            brayach.Broy = 0;
            Assert.True((await usluga.ListAsync(zapitvane)).Succeeded);
            var tablica = brayach.Broy;

            brayach.Broy = 0;
            Assert.True((await usluga.AllAsync(zapitvane)).Succeeded);

            return (summary, tablica, brayach.Broy);
        });

    // --- Помощни ----------------------------------------------------------------------

    /// <summary>
    /// Критерий 16 през целия път (до тук — само единичните тестове на
    /// `OrderProducts`): един продукт на два реда в една поръчка (два надписа)
    /// е един запис с общата бройка, а бройките на поръчката са сборът.
    /// Поръчката е на 15.06.2022 — ден, който другите тестове не ползват;
    /// тестът я маха накрая, защото базата е обща.
    /// </summary>
    [Fact]
    public async Task Edin_produkt_na_dva_reda_e_edin_zapis_s_obshtata_broyka()
    {
        var (admin, s) = await ScenaAsync();
        var variant = await _fabrika.VariantNaAsync(s.B);
        var pusk = Guid.NewGuid().ToString("N")[..8];
        var id = Guid.CreateVersion7();
        var nomer = $"DVAREDA-{pusk}";

        OrderItem Red(int broy) => new()
        {
            Id = Guid.CreateVersion7(),
            ProductId = s.B,
            ProductVariantId = variant,
            ProductName = "Справочна писалка Б",
            Sku = "SP-B",
            Quantity = broy,
            UnitPrice = 10.00m,
            LineTotal = 10.00m * broy,
            VatRate = 0.20m,
        };

        await _fabrika.VBazataAsync(async baza =>
        {
            baza.Orders.Add(new Order
            {
                Id = id,
                Number = nomer,
                AccessToken = Guid.NewGuid().ToString("N"),
                Status = OrderStatus.Dostavena,
                Email = $"dva-reda-{pusk}{SpravkiScena.Imeyl}",
                CustomerName = "Справки Тестов",
                Phone = "0888123456",
                Subtotal = 50.00m,
                Discount = 0m,
                Total = 50.00m,
                VatRate = 0.20m,
                Items = [Red(2), Red(3)],
            });

            await baza.SaveChangesAsync();

            return await baza.Orders
                .Where(porachka => porachka.Id == id)
                .ExecuteUpdateAsync(porachka => porachka.SetProperty(pole => pole.CreatedAt, new DateTimeOffset(2022, 6, 15, 10, 0, 0, TimeSpan.Zero)));
        });

        try
        {
            var stranica = await admin.VzemiAsync<OrderReportPage>("/api/reports/orders?preset=custom&from=2022-06-15&to=2022-06-15");
            var red = Assert.Single(stranica.Items, red => red.Number == nomer);

            Assert.Equal([new OrderReportProduct("Справочна писалка Б", 5)], red.Products);
            Assert.Equal((5, 41.67m), (red.Items, red.Net));
        }
        finally
        {
            await _fabrika.VBazataAsync(async baza =>
            {
                await baza.OrderItems.Where(red => red.OrderId == id).ExecuteDeleteAsync();

                return await baza.Orders.Where(porachka => porachka.Id == id).ExecuteDeleteAsync();
            });
        }
    }

    private async Task<(HttpClient Admin, SpravkiScena Scena)> ScenaAsync()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        return (admin, await SpravkiScenata.VzemiAsync(_fabrika));
    }

    private static string Ime(SpravkiScena s, Guid id) => s.Porachki.Single(par => par.Value == id).Key;

    private static void Red(
        OrderReportRow red,
        string tip,
        int broyki,
        string? kod,
        decimal chisto,
        params (string Ime, int Broy)[] produkti)
    {
        Assert.Equal(tip, red.CustomerType);
        Assert.Equal(broyki, red.Items);
        Assert.Equal(kod, red.CouponCode);
        Assert.Equal(chisto, red.Net);
        Assert.Equal(produkti.Select(p => new OrderReportProduct(p.Ime, p.Broy)), red.Products);
    }

    private static (int, decimal, decimal, decimal) Tochka(OrderReportPointDto tochka) =>
        (tochka.Orders, tochka.Net, tochka.AverageNet, tochka.AverageItems);

    private static async Task<OrderReportSummary> ObobshtenieAsync(HttpClient klient, string zapitvane)
    {
        using var otgovor = await klient.GetAsync($"/api/reports/orders/summary?{zapitvane}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<OrderReportSummary>())!;
    }

    private static async Task<OrderReportPage> StranicaAsync(HttpClient klient, string zapitvane)
    {
        using var otgovor = await klient.GetAsync($"/api/reports/orders?{zapitvane}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<OrderReportPage>())!;
    }

    private static async Task<ProblemTyalo> OtkazAsync(HttpClient klient, string adres, string kod)
    {
        using var otgovor = await klient.GetAsync(adres);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = (await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>())!;

        Assert.Equal(kod, problem.Code);

        return problem;
    }
}
