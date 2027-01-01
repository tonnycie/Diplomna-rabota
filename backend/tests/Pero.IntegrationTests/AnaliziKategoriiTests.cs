using Pero.Application.Reports;
using Pero.Domain.Reports;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// „Анализи → Категории“ (задача „Анализи → четири справки“, 4.2): продажбата
/// се брои във всяка категория на продукта и в родителите им, във всяка по
/// веднъж; „Общо“ я брои веднъж.
/// </summary>
[Collection(ApiCollection.Ime)]
public class AnaliziKategoriiTests
{
    private const string Dekemvri = SpravkiScena.Dekemvri;

    private readonly PeroApiFactory _fabrika;

    public AnaliziKategoriiTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Redovete_i_sborat()
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await admin.VzemiAsync<CategoryReportPage>($"/api/reports/categories?{Dekemvri}");

        Assert.Equal([s.Pisane, s.Pisalki, s.Roleri, s.Podaratsi, (Guid?)null], stranica.Items.Select(red => red.CategoryId));

        Red(stranica.Items[0], ["Сцена писане"], 14, 464.18m, 3, 7);
        Red(stranica.Items[1], ["Сцена писане", "Сцена писалки"], 10, 305.07m, 2, 5);
        Red(stranica.Items[2], ["Сцена писане", "Сцена ролери"], 4, 159.11m, 1, 3);
        Red(stranica.Items[3], ["Сцена подаръци"], 3, 250.07m, 1, 3);
        Red(stranica.Items[4], ["Без категория"], 1, 9.19m, 1, 1);

        // „Общо“ брои всяка продажба веднъж — същото като в „Продукти“.
        Assert.Equal(new CategoryReportTotals(4, 15, 473.37m, 4, 7), stranica.Totals);
        Assert.Equal(5, stranica.Total);
    }

    /// <summary>„Без категория“ е винаги последна, и при обърната подредба.</summary>
    [Theory]
    [InlineData("items", false)]
    [InlineData("net", true)]
    [InlineData("name", false)]
    [InlineData("name", true)]
    public async Task Bez_kategoriya_e_vinagi_posledna(string pole, bool nizhodyashto)
    {
        var (admin, _) = await ScenaAsync();

        var stranica = await admin.VzemiAsync<CategoryReportPage>($"/api/reports/categories?{Dekemvri}&sort={pole}&desc={nizhodyashto}");

        Assert.Null(stranica.Items[^1].CategoryId);
    }

    [Fact]
    public async Task Podredbata_po_ime_e_po_palniya_pat()
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await admin.VzemiAsync<CategoryReportPage>($"/api/reports/categories?{Dekemvri}&sort=name&desc=false");

        Assert.Equal([s.Pisane, s.Pisalki, s.Roleri, s.Podaratsi, (Guid?)null], stranica.Items.Select(red => red.CategoryId));
    }

    /// <summary>А е и в писалките, и в подаръците: в сбора е веднъж (критерий 6).</summary>
    [Fact]
    public async Task Izbranite_kategorii_i_obedinenieto()
    {
        var (admin, s) = await ScenaAsync();
        var filtar = $"categoryIds={s.Pisalki}&categoryIds={s.Podaratsi}";

        var stranica = await admin.VzemiAsync<CategoryReportPage>($"/api/reports/categories?{Dekemvri}&{filtar}");
        var obobshtenie = await admin.VzemiAsync<CategoryReportSummary>($"/api/reports/categories/summary?{Dekemvri}&compare=year&{filtar}");

        Assert.Equal([s.Pisalki, s.Podaratsi], stranica.Items.Select(red => red.CategoryId));
        Red(stranica.Items[0], ["Сцена писане", "Сцена писалки"], 10, 305.07m, 2, 5);
        Red(stranica.Items[1], ["Сцена подаръци"], 3, 250.07m, 1, 3);
        Assert.Equal(new CategoryReportTotals(2, 10, 305.07m, 2, 5), stranica.Totals);

        Assert.Equal(new ReportCard(10m, 1m, TrendKind.Nagore, 900), obobshtenie.Cards.Items);
        Assert.Equal(305.07m, obobshtenie.Cards.Net.Value);
        Assert.Equal(83.33m, obobshtenie.Cards.Net.Previous);
        Assert.Equal(new ReportCard(5m, 1m, TrendKind.Nagore, 400), obobshtenie.Cards.Orders);

        Assert.Equal([s.Pisalki.ToString(), s.Podaratsi.ToString()], obobshtenie.Series.Select(seriya => seriya.Key));
        Assert.Equal(["Сцена писане › Сцена писалки", "Сцена подаръци"], obobshtenie.Series.Select(seriya => seriya.Name));
        Assert.Equal([305.07m, 250.07m], obobshtenie.Series.Select(seriya => seriya.Net));
    }

    /// <summary>Числото на една категория е същото с филтър и без филтър.</summary>
    [Fact]
    public async Task Tarseneto_e_po_sobstvenoto_ime()
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await admin.VzemiAsync<CategoryReportPage>($"/api/reports/categories?{Dekemvri}&q={Uri.EscapeDataString("писалки")}");

        var red = Assert.Single(stranica.Items);

        Assert.Equal(s.Pisalki, red.CategoryId);
        Red(red, ["Сцена писане", "Сцена писалки"], 10, 305.07m, 2, 5);
        Assert.Equal(new CategoryReportTotals(1, 10, 305.07m, 2, 5), stranica.Totals);
    }

    [Fact]
    public async Task Izbrana_bez_prodazhbi_i_nesashtestvuvashta()
    {
        var (admin, s) = await ScenaAsync();

        var prazna = await admin.VzemiAsync<CategoryReportPage>(
            $"/api/reports/categories?preset=custom&from=2024-06-01&to=2024-06-30&categoryIds={s.Roleri}");
        var nyama = await admin.VzemiAsync<CategoryReportPage>($"/api/reports/categories?{Dekemvri}&categoryIds={Guid.CreateVersion7()}");
        var nyamaKarti = await admin.VzemiAsync<CategoryReportSummary>($"/api/reports/categories/summary?{Dekemvri}&categoryIds={Guid.CreateVersion7()}");

        Red(Assert.Single(prazna.Items), ["Сцена писане", "Сцена ролери"], 0, 0m, 0, 0);
        Assert.Empty(nyama.Items);
        Assert.Equal(new CategoryReportTotals(0, 0, 0m, 0, 0), nyama.Totals);
        Assert.Equal(0m, nyamaKarti.Cards.Items.Value);
    }

    [Fact]
    public async Task Nad_pet_e_otkaz()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var shest = string.Join("&", Enumerable.Range(0, 6).Select(_ => $"categoryIds={Guid.CreateVersion7()}"));

        var problem = await admin.OtkazAsync($"/api/reports/categories/summary?{shest}", "report.too_many_categories");

        Assert.Equal("Сравняват се до 5 категории.", problem.Title);
        await admin.OtkazAsync($"/api/reports/categories?{shest}", "report.too_many_categories");
    }

    private static void Red(CategoryReportRow red, string[] pat, int broyki, decimal chisto, int produkti, int porachki)
    {
        Assert.Equal(pat, red.Path);
        Assert.Equal((broyki, chisto, produkti, porachki), (red.Items, red.Net, red.Products, red.Orders));
    }

    private async Task<(HttpClient Admin, SpravkiScena Scena)> ScenaAsync()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        return (admin, await SpravkiScenata.VzemiAsync(_fabrika));
    }
}
