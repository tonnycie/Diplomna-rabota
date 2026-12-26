using System.Text.Json;
using Pero.Domain.Audit;
using Pero.Domain.Catalog;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Поредният номер на продукта, който панелът показва като „ID“ (Р177).
///
/// Префиксът е `nm`. Номерата не се сравняват с точни числа: базата е обща и
/// колко продукта има в нея, зависи от реда на тестовете.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductNumberTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductNumberTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Vseki_nov_produkt_poluchava_po_golyam_nomer()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("nm1");

        await klient.ProduktAsync(osnova, "Първи nm1", "nm1-parvi");
        await klient.ProduktAsync(osnova, "Втори nm1", "nm1-vtori");

        var parvi = await RedAsync(klient, "nm1-parvi");
        var vtori = await RedAsync(klient, "nm1-vtori");

        Assert.True(parvi.Number > 0);
        Assert.True(vtori.Number > parvi.Number);
    }

    [Fact]
    public async Task Promyanata_ne_smenya_nomera()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("nm2");
        var produkt = await klient.ProduktAsync(osnova, "Преди nm2", "nm2-produkt");
        var predi = await RedAsync(klient, "nm2-produkt");

        await klient.ZapishiAsync<ProduktDetailTyalo>(
            $"/api/products/{produkt.Id}",
            ProduktPomoshtnitsi.TyaloNaProdukt(osnova, "След nm2", "nm2-produkt"));

        var sled = await RedAsync(klient, "nm2-produkt");

        Assert.Equal("След nm2", sled.Name);
        Assert.Equal(predi.Number, sled.Number);
        Assert.True(sled.Number > 0);
    }

    /// <summary>
    /// Дневникът се събира преди записа, а номера го дава базата: нулата, която
    /// стои дотогава, не е номер и не бива да се чете като такъв.
    /// </summary>
    [Fact]
    public async Task Dnevnikat_pri_sazdavane_ne_kazva_nomer()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("nm3");
        var produkt = await klient.ProduktAsync(osnova, "Записан nm3", "nm3-produkt");

        var promeni = await PromeniAsync(klient, produkt.Id, AuditActions.Created);

        Assert.True(promeni.TryGetProperty("Name", out _));
        Assert.False(promeni.TryGetProperty("Number", out _));
    }

    /// <summary>След изтриването само дневникът помни кой е бил този номер.</summary>
    [Fact]
    public async Task Dnevnikat_pri_iztrivane_kazva_istinskiya_nomer()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("nm4");
        var produkt = await klient.ProduktAsync(osnova, "Изтрит nm4", "nm4-produkt");
        var red = await RedAsync(klient, "nm4-produkt");

        await klient.PremestiVKoshchetoAsync(produkt.Id);

        using var iztrivane = await klient.DeleteAsync($"/api/products/{produkt.Id}");

        iztrivane.EnsureSuccessStatusCode();

        var promeni = await PromeniAsync(klient, produkt.Id, AuditActions.Deleted);

        Assert.Equal(red.Number, promeni.GetProperty("Number").GetProperty("predi").GetInt32());
    }

    private static async Task<ProduktRedTyalo> RedAsync(HttpClient klient, string slug) =>
        Assert.Single((await klient.TarsiProduktiAsync($"search={slug}")).Items);

    private static async Task<JsonElement> PromeniAsync(
        HttpClient klient,
        Guid produkt,
        string deystvie)
    {
        var red = await klient.RedVDnevnikaAsync(
            produkt, AuditActions.For(Product.AuditType, deystvie));

        return JsonDocument.Parse(red.Changes!).RootElement;
    }
}
