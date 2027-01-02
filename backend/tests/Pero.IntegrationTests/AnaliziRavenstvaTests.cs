using System.Net;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Reports;
using Pero.Domain.Common;
using Pero.Domain.Orders;
using Pero.Domain.Reports;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Равенствата между страниците (задача „Анализи → четири справки“, 4.4) и
/// общото за осемте нови адреса. Едно и също име е едно и също число навсякъде;
/// точни числа не трябват, затова чуждите поръчки не пречат.
/// </summary>
[Collection(ApiCollection.Ime)]
public class AnaliziRavenstvaTests
{
    private readonly PeroApiFactory _fabrika;

    public AnaliziRavenstvaTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    public static TheoryData<string, string> Periodi()
    {
        // Периодите на `AnaliziPrihodiTests.PeriodiISravneniya` (следва го, ако
        // списъкът порасне) плюс декември 2024 — сцената на четирите справки.
        var danni = AnaliziPrihodiTests.PeriodiISravneniya();

        danni.Add(SpravkiScena.Dekemvri, "year");
        danni.Add(SpravkiScena.Dekemvri, "period");

        return danni;
    }

    /// <summary>Критерий 5: „Поръчки“ = „Продукти“ = „Приходи“; „Категории“ = „Продукти“; „Кодове“ = „Поръчки“ с код.</summary>
    [Theory]
    [MemberData(nameof(Periodi))]
    public async Task Chislata_sa_ednakvi_na_stranicite(string period, string sravnenie)
    {
        var admin = await AdminSScenaAsync();
        var z = $"{period}&compare={sravnenie}";

        var porachki = await admin.VzemiAsync<OrderReportSummary>($"/api/reports/orders/summary?{z}");
        var porachkiRedove = await admin.VzemiAsync<OrderReportPage>($"/api/reports/orders?{z}");
        var produkti = await admin.VzemiAsync<ProductReportSummary>($"/api/reports/products/summary?{z}");
        var produktiRedove = await admin.VzemiAsync<ProductReportPage>($"/api/reports/products?{z}");
        var prihodi = await admin.VzemiAsync<RevenueReportSummary>($"/api/reports/revenue?{z}");
        var kategorii = await admin.VzemiAsync<CategoryReportPage>($"/api/reports/categories?{z}");
        var kategoriiKarti = await admin.VzemiAsync<CategoryReportSummary>($"/api/reports/categories/summary?{z}");
        var kodove = await admin.VzemiAsync<CouponReportSummary>($"/api/reports/coupons/summary?{z}");
        var sKod = await admin.VzemiAsync<OrderReportSummary>($"/api/reports/orders/summary?{z}&show=coupon");

        // Поръчки: картите = „Продукти“ и „Приходи“, за периода и за сравнението.
        Assert.Equal(produkti.Cards.Orders, porachki.Cards.Orders);
        Assert.Equal(produkti.Cards.Net, porachki.Cards.Net);
        Assert.Equal(prihodi.Totals.Orders, porachki.Cards.Orders.Value);
        Assert.Equal(prihodi.Cards.Net.Value, porachki.Cards.Net.Value);
        Assert.Equal(prihodi.Cards.Net.Previous, porachki.Cards.Net.Previous);
        Assert.Equal(prihodi.ComparisonPoints.Sum(tochka => tochka.Orders), porachki.Cards.Orders.Previous);

        // Поръчки: бройките и продуктите в сбора = „Продукти“.
        Assert.Equal(produktiRedove.Totals.Items, porachkiRedove.Totals.Items);
        Assert.Equal(produktiRedove.Totals.Products, porachkiRedove.Totals.Products);

        // Категории: сборът = „Продукти“; без филтър картите са също тези.
        Assert.Equal(produktiRedove.Totals.Items, kategorii.Totals.Items);
        Assert.Equal(produktiRedove.Totals.Net, kategorii.Totals.Net);
        Assert.Equal(produktiRedove.Totals.Products, kategorii.Totals.Products);
        Assert.Equal(produktiRedove.Totals.Orders, kategorii.Totals.Orders);
        Assert.Equal(produkti.Cards.Net, kategoriiKarti.Cards.Net);
        Assert.Equal(produkti.Cards.Items, kategoriiKarti.Cards.Items);
        Assert.Equal(produkti.Cards.Orders, kategoriiKarti.Cards.Orders);

        // Кодове: картата „Поръчки с код“ = „Поръчки“ с „С код за отстъпка“.
        Assert.Equal(sKod.Cards.Orders, kodove.Cards.Orders);
    }

    /// <summary>Периодите на равенствата плюс март 2022 — контролната сцена на „Печалба“.</summary>
    public static TheoryData<string, string> PeriodiSPechalbata()
    {
        var danni = Periodi();

        danni.Add("preset=custom&from=2022-03-01&to=2022-03-31", "year");
        danni.Add("preset=custom&from=2022-03-01&to=2022-03-31", "period");

        return danni;
    }

    /// <summary>
    /// „Печалба“ (задача „Доставка с карта, данъци и печалба“, 9.2.3): „Чисти
    /// продажби“ е едно число в „Продукти“, „Приходи“, „Поръчки“, „Категории“
    /// (Общо) и „Печалба“; „Доставка“ — в „Приходи“ и „Печалба“; „Общо продажби“
    /// е сборът на `Order.Total` на невърнатите поръчки в периода.
    /// </summary>
    [Theory]
    [MemberData(nameof(PeriodiSPechalbata))]
    public async Task Pechalbata_e_sas_sashtite_chisla(string period, string sravnenie)
    {
        var admin = await AdminSScenaAsync();
        await PechalbaScenata.VzemiAsync(_fabrika);
        var z = $"{period}&compare={sravnenie}";

        var pechalba = await admin.VzemiAsync<ProfitReportSummary>($"/api/reports/profit?{z}");
        var prihodi = await admin.VzemiAsync<RevenueReportSummary>($"/api/reports/revenue?{z}");
        var produkti = await admin.VzemiAsync<ProductReportSummary>($"/api/reports/products/summary?{z}");
        var porachki = await admin.VzemiAsync<OrderReportSummary>($"/api/reports/orders/summary?{z}");
        var kategorii = await admin.VzemiAsync<CategoryReportPage>($"/api/reports/categories?{z}");

        // Цялата карта — числото, предишното, посоката и процентът.
        Assert.Equal(prihodi.Cards.Net, pechalba.Cards.Net);
        Assert.Equal(produkti.Cards.Net, pechalba.Cards.Net);
        Assert.Equal(porachki.Cards.Net, pechalba.Cards.Net);
        Assert.Equal(kategorii.Totals.Net, pechalba.Cards.Net.Value);
        Assert.Equal(prihodi.Cards.Shipping, pechalba.Cards.Shipping);
        Assert.Equal(prihodi.Cards.Vat.Value, pechalba.Vat);
        Assert.Equal(prihodi.Totals.Orders, pechalba.Totals.Orders);
        Assert.Equal(prihodi.Period, pechalba.Period);
        Assert.Equal(prihodi.Comparison, pechalba.Comparison);

        // Точките на двете страници са едни и същи кофи със същите числа.
        Assert.Equal(
            prihodi.Points.Select(tochka => (tochka.Start, tochka.Hour, tochka.Orders, tochka.Net, tochka.Shipping)),
            pechalba.Points.Select(tochka => (tochka.Start, tochka.Hour, tochka.Orders, tochka.Net, tochka.Shipping)));

        // „Общо продажби“ — направо от поръчките, по българските дни на периода.
        var ot = ShopTime.StartOfDay(prihodi.Period.From);
        var doKray = ShopTime.StartOfDay(prihodi.Period.To.AddDays(1));
        var obshto = await _fabrika.VBazataAsync(baza => baza.Orders
            .Where(porachka => porachka.Status != OrderStatus.Otkazana
                && porachka.Status != OrderStatus.Vrasteno
                && porachka.TrashedAt == null
                && porachka.CreatedAt >= ot
                && porachka.CreatedAt < doKray)
            .SumAsync(porachka => porachka.Total));

        Assert.Equal(obshto, prihodi.Cards.Total.Value);
    }

    /// <summary>„Намаление“ = „Отстъпки от купони“ — само в 2023–2024, където всяка отстъпка е от код (критерий 8).</summary>
    [Theory]
    [InlineData(SpravkiScena.Dekemvri, "year")]
    [InlineData(SpravkiScena.Dekemvri, "period")]
    [InlineData("preset=custom&from=2024-01-01&to=2024-12-31", "year")]
    public async Task Namalenieto_e_otstapkite_ot_kuponi(string period, string sravnenie)
    {
        var admin = await AdminSScenaAsync();
        var z = $"{period}&compare={sravnenie}";

        var kodove = await admin.VzemiAsync<CouponReportSummary>($"/api/reports/coupons/summary?{z}");
        var prihodi = await admin.VzemiAsync<RevenueReportSummary>($"/api/reports/revenue?{z}");

        Assert.Equal(prihodi.Cards.Coupons.Value, kodove.Cards.Amount.Value);
        Assert.Equal(prihodi.Cards.Coupons.Previous, kodove.Cards.Amount.Previous);
        Assert.True(kodove.Cards.Amount.Value > 0m);
    }

    /// <summary>Ред на вариация = същият ред в „Продукти“.</summary>
    [Theory]
    [MemberData(nameof(Periodi))]
    public async Task Redat_na_variaciya_e_kato_v_produkti(string period, string sravnenie)
    {
        var admin = await AdminSScenaAsync();
        var z = $"{period}&compare={sravnenie}";

        var variacii = await admin.VzemiAsync<VariationReportPage>($"/api/reports/variations?{z}&pageSize=200");

        foreach (var variaciya in variacii.Items)
        {
            var produkti = await admin.VzemiAsync<ProductReportPage>($"/api/reports/products?{z}&productIds={variaciya.ProductId}");
            var red = Assert.Single(produkti.Items);

            Assert.Equal(
                (red.Name, red.Sku, red.InTrash, red.Items, red.Net, red.Orders, red.Variations, red.Stock, red.TracksStock),
                (variaciya.Name, variaciya.Sku, variaciya.InTrash, variaciya.Items, variaciya.Net, variaciya.Orders,
                    variaciya.Siblings, variaciya.Stock, variaciya.TracksStock));
        }
    }

    /// <summary>Картата = сборът на точките = сборът на таблицата, за трите нови справки.</summary>
    [Theory]
    [MemberData(nameof(Periodi))]
    public async Task Kartata_tochkite_i_sborat(string period, string sravnenie)
    {
        var admin = await AdminSScenaAsync();
        var z = $"{period}&compare={sravnenie}";

        var vK = await admin.VzemiAsync<VariationReportSummary>($"/api/reports/variations/summary?{z}");
        var vT = await admin.VzemiAsync<VariationReportPage>($"/api/reports/variations?{z}");

        Assert.Equal(vK.Cards.Net.Value, vK.Points.Sum(tochka => tochka.Net));
        Assert.Equal(vK.Cards.Items.Value, vK.Points.Sum(tochka => tochka.Items));
        Assert.Equal(vK.Cards.Net.Value, vT.Totals.Net);
        Assert.Equal(vK.Cards.Orders.Value, vT.Totals.Orders);
        Assert.Equal(vK.Cards.Net.Previous, vK.ComparisonPoints.Sum(tochka => tochka.Net));

        var kK = await admin.VzemiAsync<CategoryReportSummary>($"/api/reports/categories/summary?{z}");
        var kT = await admin.VzemiAsync<CategoryReportPage>($"/api/reports/categories?{z}");

        Assert.Equal(kK.Cards.Net.Value, kK.Points.Sum(tochka => tochka.Net));
        Assert.Equal(kK.Cards.Net.Value, kT.Totals.Net);
        Assert.Equal(kK.Cards.Items.Value, kT.Totals.Items);
        Assert.Equal(kK.Cards.Orders.Value, kT.Totals.Orders);

        var cK = await admin.VzemiAsync<CouponReportSummary>($"/api/reports/coupons/summary?{z}");
        var cT = await admin.VzemiAsync<CouponReportPage>($"/api/reports/coupons?{z}");

        Assert.Equal(cK.Cards.Orders.Value, cK.Points.Sum(tochka => tochka.Orders));
        Assert.Equal(cK.Cards.Amount.Value, cK.Points.Sum(tochka => tochka.Amount));
        Assert.Equal(cK.Cards.Orders.Value, cT.Totals.Orders);
        Assert.Equal(cK.Cards.Amount.Value, cT.Totals.Amount);
        Assert.Equal(cT.Totals.Returned, cK.Points.Sum(tochka => tochka.Returned));
        Assert.Equal(cK.Cards.Amount.Previous, cK.ComparisonPoints.Sum(tochka => tochka.Amount));
    }

    // --- Осемте адреса ------------------------------------------------------------------

    public static TheoryData<string> Adresite() =>
    [
        "/api/reports/orders/summary",
        "/api/reports/orders",
        "/api/reports/variations/summary",
        "/api/reports/variations",
        "/api/reports/categories/summary",
        "/api/reports/categories",
        "/api/reports/coupons/summary",
        "/api/reports/coupons",
    ];

    [Theory]
    [MemberData(nameof(Adresite))]
    public async Task Bez_vhod_401_redaktor_403_upravitel_200(string adres)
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
    [MemberData(nameof(Adresite))]
    public async Task Otkazite_na_perioda_i_sravnenieto(string adres)
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await admin.OtkazAsync($"{adres}?preset=decade", "report.invalid_period");
        await admin.OtkazAsync($"{adres}?preset=custom&from=2024-12-10&to=2024-12-01", "report.invalid_period");
        await admin.OtkazAsync($"{adres}?preset=custom&from=2010-01-01&to=2024-12-31", "report.period_too_long");
        await admin.OtkazAsync($"{adres}?compare=decade", "report.unknown_comparison");
        await admin.OtkazAsync($"{adres}?preset=custom&from=abc&to=2024-12-01", "validation_failed");
    }

    [Theory]
    [InlineData("/api/reports/orders")]
    [InlineData("/api/reports/variations")]
    [InlineData("/api/reports/categories")]
    [InlineData("/api/reports/coupons")]
    public async Task Otkazite_na_tablicata(string adres)
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await admin.OtkazAsync($"{adres}?sort=price", "report.unknown_sort");
        await admin.OtkazAsync($"{adres}?pageSize=0", "validation_failed");
        await admin.OtkazAsync($"{adres}?pageSize=201", "validation_failed");
        await admin.OtkazAsync($"{adres}?page=0", "validation_failed");
    }

    [Theory]
    [InlineData("/api/reports/variations")]
    [InlineData("/api/reports/categories")]
    [InlineData("/api/reports/coupons")]
    public async Task Tarseneto_nad_sto_znaka(string adres)
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await admin.OtkazAsync($"{adres}?q={new string('а', 101)}", "validation_failed");
        await admin.OtkazAsync($"{adres}/summary?q={new string('а', 101)}", "validation_failed");
    }

    /// <summary>Критерий 10: име, имейл и телефон на клиента няма в нито един отговор.</summary>
    [Theory]
    [MemberData(nameof(Adresite))]
    public async Task Lichnite_danni_ne_izlizat(string adres)
    {
        var admin = await AdminSScenaAsync();

        foreach (var period in new[] { SpravkiScena.Dekemvri, "preset=custom&from=2023-01-01&to=2024-12-31", "preset=all" })
        {
            var tekst = await admin.GetStringAsync($"{adres}?{period}");

            Assert.DoesNotContain(SpravkiScena.Imeyl, tekst, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Справки Тестов", tekst, StringComparison.Ordinal);
            Assert.DoesNotContain("0888123456", tekst, StringComparison.Ordinal);
        }
    }

    /// <summary>Критерий 12: еднакъв брой SQL заявки за ден и за година, за трите нови справки.</summary>
    [Fact]
    public async Task Brayat_sql_zayavki_ne_zavisi_ot_perioda()
    {
        await AdminSScenaAsync();

        var den = (new DateOnly(2024, 12, 5), new DateOnly(2024, 12, 5));
        var godina = (new DateOnly(2024, 1, 1), new DateOnly(2024, 12, 31));

        Assert.Equal(await Variacii(den), await Variacii(godina));
        Assert.Equal(await Kategorii(den), await Kategorii(godina));
        Assert.Equal(await Kodove(den), await Kodove(godina));
    }

    private Task<(int, int, int)> Variacii((DateOnly Ot, DateOnly Do) period) =>
        BrayachNaSql.SBrayachAsync(_fabrika, async (baza, chasovnik, brayach) =>
        {
            var usluga = new VariationReportService(baza, chasovnik);
            var zapitvane = new VariationReportQuery { Preset = ReportPreset.Personalen, From = period.Ot, To = period.Do };

            return await TriAsync(brayach, () => usluga.SummaryAsync(zapitvane), () => usluga.ListAsync(zapitvane), () => usluga.AllAsync(zapitvane));
        });

    private Task<(int, int, int)> Kategorii((DateOnly Ot, DateOnly Do) period) =>
        BrayachNaSql.SBrayachAsync(_fabrika, async (baza, chasovnik, brayach) =>
        {
            var usluga = new CategoryReportService(baza, chasovnik);
            var zapitvane = new CategoryReportQuery { Preset = ReportPreset.Personalen, From = period.Ot, To = period.Do };

            return await TriAsync(brayach, () => usluga.SummaryAsync(zapitvane), () => usluga.ListAsync(zapitvane), () => usluga.AllAsync(zapitvane));
        });

    private Task<(int, int, int)> Kodove((DateOnly Ot, DateOnly Do) period) =>
        BrayachNaSql.SBrayachAsync(_fabrika, async (baza, chasovnik, brayach) =>
        {
            var usluga = new CouponReportService(baza, chasovnik);
            var zapitvane = new CouponReportQuery { Preset = ReportPreset.Personalen, From = period.Ot, To = period.Do };

            return await TriAsync(brayach, () => usluga.SummaryAsync(zapitvane), () => usluga.ListAsync(zapitvane), () => usluga.AllAsync(zapitvane));
        });

    private static async Task<(int, int, int)> TriAsync<T1, T2, T3>(
        BrayachNaSql brayach,
        Func<Task<Pero.Application.Common.Models.Result<T1>>> summary,
        Func<Task<Pero.Application.Common.Models.Result<T2>>> tablica,
        Func<Task<Pero.Application.Common.Models.Result<T3>>> fayl)
    {
        brayach.Broy = 0;
        Assert.True((await summary()).Succeeded);
        var zaSummary = brayach.Broy;

        brayach.Broy = 0;
        Assert.True((await tablica()).Succeeded);
        var zaTablica = brayach.Broy;

        brayach.Broy = 0;
        Assert.True((await fayl()).Succeeded);

        return (zaSummary, zaTablica, brayach.Broy);
    }

    private async Task<HttpClient> AdminSScenaAsync()
    {
        await SpravkiScenata.VzemiAsync(_fabrika);

        return await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
    }
}
