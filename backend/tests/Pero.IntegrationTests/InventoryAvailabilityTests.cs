using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Stock;
using Pero.Domain.Stock;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Р207: каталогът, продуктовата страница, количката, поръчката и складът
/// отговарят еднакво на „може ли да се купи“. Правилото има свой единичен тест;
/// тук се пази, че всички го питат.
/// </summary>
[Collection(ApiCollection.Ime)]
public class InventoryAvailabilityTests
{
    private readonly PeroApiFactory _fabrika;

    public InventoryAvailabilityTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    /// <summary>Таблица Б от договора, ред по ред.</summary>
    [Theory]
    [InlineData(true, 12, 5, StockStatus.OutOfStock, true, 12, false, false)]
    [InlineData(true, 4, 5, StockStatus.OutOfStock, true, 4, true, true)]
    [InlineData(true, 250, null, StockStatus.OutOfStock, true, 99, false, false)]
    [InlineData(true, 0, 5, StockStatus.InStock, false, 0, false, true)]
    [InlineData(false, 28, 50, StockStatus.InStock, true, 99, false, false)]
    [InlineData(false, 28, 5, StockStatus.OutOfStock, false, 0, false, false)]
    public async Task Vsichki_kazvat_edno(
        bool sledi, int nalichnost, int? prag, StockStatus status,
        bool mozhe, int nayMnogo, bool posledni, bool vPismoto)
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(nalichnost);

        // Количката се пълни, докато още се продава: така се вижда какво става с
        // ред, който вече е вътре.
        await ZadayAsync(produkt.Variant, sledi: false, StockStatus.InStock, null);

        var kupuvach = await scena.KupuvachAsync((produkt.Variant, 1));

        await ZadayAsync(produkt.Variant, sledi, status, prag);

        var pokazano = sledi ? nalichnost : 0;

        // --- Каталогът
        var nameren = await ChetiAsync(kupuvach, $"/api/catalog/search?q={produkt.Sku}");
        var karta = nameren.GetProperty("items").EnumerateArray()
            .Single(red => red.GetProperty("id").GetGuid() == produkt.Id);

        Assert.Equal(mozhe, karta.GetProperty("inStock").GetBoolean());

        // --- Продуктовата страница
        var stranica = await ChetiAsync(kupuvach, $"/api/catalog/product/{produkt.Slug}");
        var variant = stranica.GetProperty("variant");

        Assert.Equal(mozhe, stranica.GetProperty("anyInStock").GetBoolean());
        Assert.Equal(mozhe, variant.GetProperty("inStock").GetBoolean());
        Assert.Equal(posledni, variant.GetProperty("lowStock").GetBoolean());
        Assert.Equal(nayMnogo, variant.GetProperty("maxQuantity").GetInt32());
        Assert.Equal(pokazano, variant.GetProperty("stock").GetInt32());

        // --- Количката
        var red = Assert.Single(
            (await ChetiAsync(kupuvach, "/api/cart")).GetProperty("items").EnumerateArray());

        Assert.Equal(mozhe ? "Nyama" : "Izcherpan", red.GetProperty("warning").GetString());
        Assert.Equal(nayMnogo, red.GetProperty("maxQuantity").GetInt32());
        Assert.Equal(pokazano, red.GetProperty("stock").GetInt32());

        using (var dobavyane = await kupuvach.PostAsJsonAsync(
            "/api/cart/items", new { productVariantId = produkt.Variant, quantity = 1 }))
        {
            Assert.Equal(mozhe, dobavyane.IsSuccessStatusCode);

            if (!mozhe)
            {
                Assert.Equal("cart.out_of_stock", (await dobavyane.ProblemAsync())!.Code);
            }
        }

        // --- Складът и дневното писмо
        var pod = (await scena.Admin.GetFromJsonAsync<LowStockRow[]>("/api/stock/low"))!;

        Assert.Equal(vPismoto, pod.Any(edin => edin.Sku == produkt.Sku));

        // --- Поръчката: най-много колкото е позволено, нито една повече
        var kolichestvo = mozhe ? nayMnogo : 1;

        using (var smyana = await kupuvach.PutAsJsonAsync(
            $"/api/cart/items/{red.GetProperty("id").GetGuid()}", new { quantity = kolichestvo }))
        {
            smyana.EnsureSuccessStatusCode();
        }

        using var porachka = await SkladScena.ZayaviAsync(
            kupuvach, await SkladScena.SumataAsync(kupuvach));

        Assert.Equal(mozhe ? HttpStatusCode.Created : HttpStatusCode.Conflict, porachka.StatusCode);
        Assert.Equal(
            nalichnost - (sledi && mozhe ? kolichestvo : 0),
            await scena.StockAsync(produkt.Variant));

        await scena.PragAsync(produkt.Variant, null);
        await _fabrika.SkladatENaredAsync(produkt.Variant);
    }

    /// <summary>
    /// Списъкът на склада: без следене няма числа, старото не подрежда, а
    /// „изчерпани“ значи „не може да се купи“.
    /// </summary>
    [Fact]
    public async Task Skladat_ne_pokazva_i_ne_podrezhda_po_staroto_chislo()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var sledeni = await scena.ProduktAsync(9);
        var vNalichnost = await scena.ProduktAsync(28);
        var izcherpan = await scena.ProduktAsync(3);

        await scena.PorachkaAsync((sledeni.Variant, 2));
        await ZadayAsync(vNalichnost.Variant, sledi: false, StockStatus.InStock, 50);
        await ZadayAsync(izcherpan.Variant, sledi: false, StockStatus.OutOfStock, 50);

        async Task<StockRow> RedAsync(SkladProdukt produkt) =>
            Assert.Single((await scena.Admin.GetFromJsonAsync<StockPage>(
                $"/api/stock?q={produkt.Sku}"))!.Items);

        var red = await RedAsync(sledeni);

        Assert.Equal((7, 2, 9), (red.Stock, red.Reserved, red.OnShelf));
        Assert.True(red.TrackStock);

        var bez = await RedAsync(vNalichnost);

        Assert.Equal((0, null, null), (bez.Stock, bez.Reserved, bez.OnShelf));
        Assert.False(bez.TrackStock);
        Assert.Equal("InStock", bez.StockStatus);
        Assert.False(bez.PodPraga);
        Assert.False(bez.Izcherpan);

        Assert.True((await RedAsync(izcherpan)).Izcherpan);

        // Последната страница: всички без следене са след всички следени.
        var vsichki = new List<StockRow>();

        for (var nomer = 1; ; nomer++)
        {
            var stranica = (await scena.Admin.GetFromJsonAsync<StockPage>(
                $"/api/stock?pageSize=200&page={nomer}"))!;

            vsichki.AddRange(stranica.Items);

            if (vsichki.Count >= stranica.Total)
            {
                break;
            }
        }

        var parvi = vsichki.FindIndex(edin => !edin.TrackStock);

        Assert.True(parvi > 0);
        Assert.All(vsichki.Skip(parvi), edin => Assert.False(edin.TrackStock));

        var izcherpani = (await scena.Admin.GetFromJsonAsync<StockPage>(
            "/api/stock?outOfStock=true&pageSize=200"))!.Items.Select(edin => edin.Sku).ToHashSet();

        Assert.Contains(izcherpan.Sku, izcherpani);
        Assert.DoesNotContain(vNalichnost.Sku, izcherpani);
    }

    /// <summary>Списъкът с продукти: сборът е само от следените, а без тях няма число.</summary>
    [Fact]
    public async Task Spisakat_s_produkti_znae_koi_se_sledi()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var sledeni = await scena.ProduktAsync(9);
        var bez = await scena.ProduktAsync(28);

        await ZadayAsync(bez.Variant, sledi: false, StockStatus.InStock, 50);

        async Task<JsonElement> RedAsync(SkladProdukt produkt) =>
            (await ChetiAsync(scena.Admin, $"/api/products?search={produkt.Sku}"))
                .GetProperty("items").EnumerateArray().Single();

        var parvi = await RedAsync(sledeni);
        var vtori = await RedAsync(bez);

        Assert.True(parvi.GetProperty("tracksStock").GetBoolean());
        Assert.Equal(9, parvi.GetProperty("totalStock").GetInt32());
        Assert.False(vtori.GetProperty("tracksStock").GetBoolean());
        Assert.Equal(0, vtori.GetProperty("totalStock").GetInt32());
        Assert.False(vtori.GetProperty("belowThreshold").GetBoolean());
    }

    /// <summary>Р210: баркодът и номерът от производителя излизат за Google, само когато ги има.</summary>
    [Fact]
    public async Task Gtin_i_mpn_izlizat_za_google()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var sBarkod = await scena.ProduktAsync(3);
        var bez = await scena.ProduktAsync(3);

        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.Id == sBarkod.Variant)
            .ExecuteUpdateAsync(red => red
                .SetProperty(x => x.Gtin, "0012345678905")
                .SetProperty(x => x.Mpn, "1904823")));

        var html = await scena.Admin.GetStringAsync($"/produkt/{sBarkod.Slug}");

        Assert.Contains("\"gtin\":\"0012345678905\"", html, StringComparison.Ordinal);
        Assert.Contains("\"mpn\":\"1904823\"", html, StringComparison.Ordinal);

        var praznoto = await scena.Admin.GetStringAsync($"/produkt/{bez.Slug}");

        Assert.DoesNotContain("\"gtin\"", praznoto, StringComparison.Ordinal);
        Assert.DoesNotContain("\"mpn\"", praznoto, StringComparison.Ordinal);

        var variant = (await ChetiAsync(scena.Admin, $"/api/catalog/product/{sBarkod.Slug}"))
            .GetProperty("variant");

        Assert.Equal("0012345678905", variant.GetProperty("gtin").GetString());
        Assert.Equal("1904823", variant.GetProperty("mpn").GetString());
    }

    private Task ZadayAsync(Guid variant, bool sledi, StockStatus status, int? prag) =>
        _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.Id == variant)
            .ExecuteUpdateAsync(red => red
                .SetProperty(x => x.TrackStock, sledi)
                .SetProperty(x => x.StockStatus, status)
                .SetProperty(x => x.LowStockThreshold, prag)));

    private static async Task<JsonElement> ChetiAsync(HttpClient klient, string pat)
    {
        using var dokument = JsonDocument.Parse(await klient.GetStringAsync(pat));

        return dokument.RootElement.Clone();
    }
}
