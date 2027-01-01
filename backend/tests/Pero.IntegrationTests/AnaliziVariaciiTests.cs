using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Catalog;
using Pero.Application.Reports;
using Pero.Domain.Catalog;
using Pero.Domain.Reports;
using Pero.Domain.Stock;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// „Анализи → Вариации“ (задача „Анализи → четири справки“, 4.1): сметката
/// на „Продукти“ само за членовете на групи (Р221). Групата на сцената е А, В,
/// Г и Д (в кошчето); Б не е в група.
/// </summary>
[Collection(ApiCollection.Ime)]
public class AnaliziVariaciiTests
{
    private const string Dekemvri = SpravkiScena.Dekemvri;

    private readonly PeroApiFactory _fabrika;

    public AnaliziVariaciiTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Redovete_i_sborat()
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await admin.VzemiAsync<VariationReportPage>($"/api/reports/variations?{Dekemvri}");

        Assert.Equal([s.V, s.A], stranica.Items.Select(red => red.ProductId));

        var v = stranica.Items[0];
        var a = stranica.Items[1];

        Assert.Equal((4, 159.11m, 3, StockState.InStock, false), (v.Items, v.Net, v.Orders, v.StockState, v.TracksStock));
        Assert.Equal((3, 250.07m, 3, StockState.Low, 3, true), (a.Items, a.Net, a.Orders, a.StockState, a.Stock, a.TracksStock));
        Assert.Equal(("Справочна писалка А", "SP-A", false), (a.Name, a.Sku, a.InTrash));

        // Г и В; Д е в кошчето и не се брои.
        Assert.Equal(2, a.Siblings);
        Assert.Equal(new VariationReportTotals(2, 7, 409.18m, 6), stranica.Totals);
    }

    [Fact]
    public async Task Kartite_s_predhodna_godina()
    {
        var (admin, _) = await ScenaAsync();

        var obobshtenie = await admin.VzemiAsync<VariationReportSummary>($"/api/reports/variations/summary?{Dekemvri}&compare=year");

        Assert.Equal(new ReportCard(7m, 3m, TrendKind.Nagore, 133), obobshtenie.Cards.Items);
        Assert.Equal(new ReportCard(409.18m, 162.48m, TrendKind.Nagore, 152), obobshtenie.Cards.Net);
        Assert.Equal(new ReportCard(6m, 2m, TrendKind.Nagore, 200), obobshtenie.Cards.Orders);
        Assert.Empty(obobshtenie.Series);
        Assert.Null(obobshtenie.Model);
    }

    /// <summary>„Един модел“: цялата група, и вариациите без продажби; Д (в кошчето, без продажби) я няма.</summary>
    [Fact]
    public async Task Edin_model_pokazva_cyalata_grupa()
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await admin.VzemiAsync<VariationReportPage>($"/api/reports/variations?{Dekemvri}&modelOf={s.A}");
        var obobshtenie = await admin.VzemiAsync<VariationReportSummary>($"/api/reports/variations/summary?{Dekemvri}&modelOf={s.A}");

        Assert.Equal([s.V, s.A, s.G], stranica.Items.Select(red => red.ProductId));

        var g = stranica.Items[2];

        Assert.Equal((0, 0m, 0, StockState.OutOfStock, 0, true), (g.Items, g.Net, g.Orders, g.StockState, g.Stock, g.TracksStock));
        Assert.Equal(new VariationReportTotals(3, 7, 409.18m, 6), stranica.Totals);
        Assert.Equal(409.18m, obobshtenie.Cards.Net.Value);
        Assert.Equal("Справочна писалка А", obobshtenie.Model);
    }

    /// <summary>Критерий 9: избор, от който не остава нито една вариация, дава празно, не всички.</summary>
    [Theory]
    [InlineData("modelOf={B}")]
    [InlineData("productIds={B}")]
    [InlineData("productIds={NYAMA}")]
    [InlineData("modelOf={NYAMA}")]
    public async Task Izbor_bez_variacii_e_prazen(string filtar)
    {
        var (admin, s) = await ScenaAsync();
        var zapitvane = $"{Dekemvri}&{filtar.Replace("{B}", s.B.ToString()).Replace("{NYAMA}", Guid.CreateVersion7().ToString())}";

        var stranica = await admin.VzemiAsync<VariationReportPage>($"/api/reports/variations?{zapitvane}");
        var obobshtenie = await admin.VzemiAsync<VariationReportSummary>($"/api/reports/variations/summary?{zapitvane}");

        Assert.Empty(stranica.Items);
        Assert.Equal(new VariationReportTotals(0, 0, 0m, 0), stranica.Totals);
        Assert.Equal(0m, obobshtenie.Cards.Net.Value);
        Assert.All(obobshtenie.Points, tochka => Assert.Equal(0m, tochka.Net));
    }

    [Fact]
    public async Task Sravnenie_na_dve_variacii()
    {
        var (admin, s) = await ScenaAsync();

        var obobshtenie = await admin.VzemiAsync<VariationReportSummary>($"/api/reports/variations/summary?{Dekemvri}&productIds={s.A}&productIds={s.V}");
        var stranica = await admin.VzemiAsync<VariationReportPage>($"/api/reports/variations?{Dekemvri}&productIds={s.A}&productIds={s.V}");

        Assert.Equal([s.A.ToString(), s.V.ToString()], obobshtenie.Series.Select(seriya => seriya.Key));
        Assert.Equal(["Справочна писалка А", "Справочна писалка В"], obobshtenie.Series.Select(seriya => seriya.Name));
        Assert.Equal([250.07m, 159.11m], obobshtenie.Series.Select(seriya => seriya.Net));
        Assert.All(obobshtenie.Series, seriya => Assert.Equal(seriya.Net, seriya.Points.Sum(tochka => tochka.Net)));
        Assert.Equal(2, stranica.Items.Count);
    }

    /// <summary>Б не е в група: от избора А и Б остава само А — без линии.</summary>
    [Fact]
    public async Task Produkt_izvan_grupa_se_propuska()
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await admin.VzemiAsync<VariationReportPage>($"/api/reports/variations?{Dekemvri}&productIds={s.A}&productIds={s.B}");
        var obobshtenie = await admin.VzemiAsync<VariationReportSummary>($"/api/reports/variations/summary?{Dekemvri}&productIds={s.A}&productIds={s.B}");

        Assert.Equal([s.A], stranica.Items.Select(red => red.ProductId));
        Assert.Empty(obobshtenie.Series);
        Assert.Equal(250.07m, obobshtenie.Cards.Net.Value);
    }

    [Fact]
    public async Task Izbranata_bez_prodazhbi_izliza_s_nuli()
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await admin.VzemiAsync<VariationReportPage>($"/api/reports/variations?{Dekemvri}&productIds={s.G}");

        var g = Assert.Single(stranica.Items);

        Assert.Equal((s.G, 0, 0m), (g.ProductId, g.Items, g.Net));
    }

    [Fact]
    public async Task Tarseneto_e_sred_chlenovete()
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await admin.VzemiAsync<VariationReportPage>($"/api/reports/variations?{Dekemvri}&q={Uri.EscapeDataString("Справочна писалка")}");

        Assert.Equal([s.V, s.A], stranica.Items.Select(red => red.ProductId));
    }

    [Theory]
    [InlineData("items", true, "V,A")]
    [InlineData("net", true, "A,V")]
    [InlineData("name", false, "A,V")]
    [InlineData("sku", true, "V,A")]
    [InlineData("stock", true, "A,V")]
    public async Task Podredbata(string pole, bool nizhodyashto, string ochakvano)
    {
        var (admin, s) = await ScenaAsync();

        var stranica = await admin.VzemiAsync<VariationReportPage>($"/api/reports/variations?{Dekemvri}&sort={pole}&desc={nizhodyashto}");

        Assert.Equal(ochakvano.Split(',').Select(bukva => bukva == "A" ? s.A : s.V), stranica.Items.Select(red => red.ProductId));
    }

    [Fact]
    public async Task Nad_pet_e_otkaz()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var shest = string.Join("&", Enumerable.Range(0, 6).Select(_ => $"productIds={Guid.CreateVersion7()}"));

        await admin.OtkazAsync($"/api/reports/variations/summary?{shest}", "report.too_many_products");
        await admin.OtkazAsync($"/api/reports/variations?{shest}", "report.too_many_products");
    }

    /// <summary>
    /// Попъпът на „Вариации“ търси само продукти в група: `hasVariations` в
    /// `GET /api/products` (6.2). Без него всичко е както досега.
    /// </summary>
    [Fact]
    public async Task Tarsachkata_na_produkti_s_variacii()
    {
        var (admin, s) = await ScenaAsync();
        var duma = Uri.EscapeDataString("Справочна писалка");

        var sVariacii = await admin.TarsiProduktiAsync($"search={duma}&hasVariations=true&pageSize=50");
        var vsichki = await admin.TarsiProduktiAsync($"search={duma}&pageSize=50");
        var bezVariacii = await admin.TarsiProduktiAsync($"search={duma}&hasVariations=false&pageSize=50");

        Assert.Equal(new[] { s.A, s.V, s.G }.Order(), sVariacii.Items.Select(red => red.Id).Order());
        Assert.Equal(new[] { s.A, s.B, s.V, s.G }.Order(), vsichki.Items.Select(red => red.Id).Order());
        Assert.Equal(vsichki.Items.Select(red => red.Id).Order(), bezVariacii.Items.Select(red => red.Id).Order());
    }

    /// <summary>
    /// Наличността в реда е като кутията „Наличност“ на продукта: статусът,
    /// бройката и „следи ли се“ са от едни и същи варианти, а единственият
    /// вариант се брои и изключен. Иначе редът казваше „В наличност“ до 0.
    /// Продуктите са без продажби — изборът ги показва с нули.
    /// </summary>
    [Fact]
    public async Task Nalichnostta_e_kato_kutiyata_i_pri_izklyuchen_edinstven_variant()
    {
        var (admin, _) = await ScenaAsync();
        var pusk = Guid.NewGuid().ToString("N")[..8];
        var osnova = await admin.OsnovaAsync($"izkl-{pusk}");
        var izklyuchen = (await admin.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(osnova, $"Изключена вариация {pusk}", $"izkl-{pusk}", $"IZKL-{pusk}", 30.00m, 5, kratko: "Тетрадка."))).Id;
        var drug = (await admin.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(osnova, $"Съседна вариация {pusk}", $"sased-{pusk}", $"SASED-{pusk}", 30.00m, 2, kratko: "Тетрадка."))).Id;

        await _fabrika.VBazataAsync(async baza =>
        {
            await baza.ProductVariants
                .Where(variant => variant.ProductId == izklyuchen)
                .ExecuteUpdateAsync(variant => variant.SetProperty(pole => pole.IsActive, false));

            var grupa = new VariantGroup { Id = Guid.CreateVersion7() };

            baza.VariantGroups.Add(grupa);
            baza.VariantGroupMembers.Add(new VariantGroupMember { VariantGroupId = grupa.Id, ProductId = izklyuchen, SortOrder = 0 });
            baza.VariantGroupMembers.Add(new VariantGroupMember { VariantGroupId = grupa.Id, ProductId = drug, SortOrder = 1 });

            return await baza.SaveChangesAsync();
        });

        var red = Assert.Single((await admin.VzemiAsync<VariationReportPage>(
            $"/api/reports/variations?{Dekemvri}&productIds={izklyuchen}")).Items);
        var kutiya = (await admin.GetFromJsonAsync<KutiyaNaProdukta>($"/api/products/{izklyuchen}"))!.StockSummary;

        Assert.Equal((StockState.InStock, 5, true), (red.StockState, red.Stock, red.TracksStock));
        Assert.Equal((kutiya.State, kutiya.ForSale, kutiya.Tracked), (red.StockState, (int?)red.Stock, red.TracksStock));
    }

    private sealed record KutiyaNaProdukta(ProductStockSummary StockSummary);

    private async Task<(HttpClient Admin, SpravkiScena Scena)> ScenaAsync()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        return (admin, await SpravkiScenata.VzemiAsync(_fabrika));
    }
}
