using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Stock;
using Pero.Domain.Orders;
using Pero.Domain.Stock;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// „Получена стока“ (Р209), отказите на „Склад“ и целият път на един вариант,
/// ред по ред от договора.
/// </summary>
[Collection(ApiCollection.Ime)]
public class InventoryReceiveTests
{
    private readonly PeroApiFactory _fabrika;

    public InventoryReceiveTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Таблица А ----------------------------------------------------------------

    /// <summary>
    /// Един вариант от началото до края, през истинското API. След всеки ред се
    /// гледат трите числа, движенията и шестте проверки.
    /// </summary>
    [Fact]
    public async Task Edin_variant_ot_nachaloto_do_kraya()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var kniga = new List<string>();

        // 1. създаден с 10
        var produkt = await scena.ProduktAsync(10);

        async Task SledAsync(int zaProdazhba, int zapazeni, params string[] dvizheniya)
        {
            kniga.AddRange(dvizheniya);

            var red = Assert.Single((await scena.Admin.GetFromJsonAsync<StockPage>(
                $"/api/stock?q={produkt.Sku}"))!.Items);

            Assert.Equal(
                (zaProdazhba, zapazeni, zaProdazhba + zapazeni),
                (red.Stock, red.Reserved, red.OnShelf));
            Assert.Equal(kniga, await scena.KnigataAsync(produkt.Variant));
            await _fabrika.SkladatENaredAsync(produkt.Variant);
        }

        async Task NeSeSlediAsync()
        {
            var red = Assert.Single((await scena.Admin.GetFromJsonAsync<StockPage>(
                $"/api/stock?q={produkt.Sku}"))!.Items);

            Assert.Equal((0, null, null, false), (red.Stock, red.Reserved, red.OnShelf, red.TrackStock));
            Assert.Equal(kniga, await scena.KnigataAsync(produkt.Variant));
            await _fabrika.SkladatENaredAsync(produkt.Variant);
        }

        await SledAsync(10, 0, "Initial +10");

        // 2. поръчка П1 за 3
        var p1 = await scena.PorachkaAsync((produkt.Variant, 3));
        await SledAsync(7, 3, "Order -3");

        // 3. получени 20 по 41,20 €
        await PoluchiAsync(scena, produkt, new { quantity = 20, unitCost = 41.20m });
        await SledAsync(27, 3, "Receipt +20");

        // 4. преброени 29 на рафта
        await ZapishiAsync(scena, produkt, inventar =>
            (inventar["onShelf"], inventar["seenOnShelf"], inventar["reason"]) = (29, 30, "Преброено"));
        await SledAsync(26, 3, "Adjustment -1");

        // 5. П1 е изпратена
        await scena.MiniPrezAsync(p1.Id, OrderStatus.Prieta, OrderStatus.Izpratena);
        await SledAsync(26, 0);

        // 6. поръчка П2 за 2, отказана
        var p2 = await scena.PorachkaAsync((produkt.Variant, 2));
        await SledAsync(24, 2, "Order -2");
        await scena.MiniPrezAsync(p2.Id, OrderStatus.Otkazana);
        await SledAsync(26, 0, "Cancel +2");

        // 7. П1 е доставена и върната
        await scena.MiniPrezAsync(p1.Id, OrderStatus.Dostavena, OrderStatus.Vrasteno);
        await SledAsync(29, 0, "Return +3");

        // 8. отписана 1
        using (var otpisvane = await scena.Admin.PostAsJsonAsync(
            $"/api/stock/{produkt.Variant}/write-off", new { quantity = 1, reason = "Счупена" }))
        {
            Assert.Equal(HttpStatusCode.OK, otpisvane.StatusCode);
        }

        await SledAsync(28, 0, "Writeoff -1");

        // 9. следенето е спряно
        await ZapishiAsync(scena, produkt, inventar =>
            (inventar["trackStock"], inventar["stockStatus"]) = (false, "OutOfStock"));
        await NeSeSlediAsync();

        // 10. статусът е „В наличност“, поръчка П3 за 5
        await ZapishiAsync(scena, produkt, inventar => inventar["stockStatus"] = "InStock");

        var p3 = await scena.PorachkaAsync((produkt.Variant, 5));

        await NeSeSlediAsync();

        // 11. следенето е включено пак, преброени 22, П3 още чака
        await ZapishiAsync(scena, produkt, inventar =>
            (inventar["trackStock"], inventar["onShelf"]) = (true, 22));
        await SledAsync(17, 5, "Adjustment -6", "Order -5");

        Assert.Equal(p3.Id, await _fabrika.VBazataAsync(baza => baza.StockMovements
            .Where(red => red.ProductVariantId == produkt.Variant && red.Quantity == -5)
            .Select(red => red.OrderId)
            .SingleAsync()));

        // 12. П3 е отказана
        await scena.MiniPrezAsync(p3.Id, OrderStatus.Otkazana);
        await SledAsync(22, 0, "Cancel +5");

        Assert.Equal(22, await _fabrika.VBazataAsync(baza => baza.StockMovements
            .Where(red => red.ProductVariantId == produkt.Variant)
            .SumAsync(red => red.Quantity)));
        Assert.Equal(22, await scena.StockAsync(produkt.Variant));
    }

    // --- Доставката --------------------------------------------------------------------

    [Fact]
    public async Task Dostavchikat_se_sazdava_vednazh_i_datata_se_izchistva()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5);
        var ime = $"Пен Трейд {Guid.NewGuid():N} ЕООД";

        await ZapishiAsync(scena, produkt, inventar => inventar["expectedOn"] = "2099-01-15");

        var red = await PoluchiAsync(scena, produkt, new
        {
            quantity = 20, unitCost = 41.20m, newSupplierName = $"  {ime} ", note = " Фактура 1834 ",
        });

        Assert.Equal((25, 0, 25), (red.Stock, red.Reserved, red.OnShelf));
        Assert.Null(await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(edin => edin.Id == produkt.Variant)
            .Select(edin => edin.ExpectedOn)
            .SingleAsync()));

        // Със същото име, но с други букви, и после избран от списъка.
        await PoluchiAsync(scena, produkt, new { quantity = 1, newSupplierName = ime.ToUpperInvariant() });

        var dostavchici = (await scena.Admin.GetFromJsonAsync<Dostavchik[]>("/api/suppliers"))!;
        var nov = Assert.Single(
            dostavchici, edin => string.Equals(edin.Name, ime, StringComparison.OrdinalIgnoreCase));

        Assert.Equal(ime, nov.Name);
        Assert.Equal(dostavchici.Select(edin => edin.Name).Order(StringComparer.Create(
            System.Globalization.CultureInfo.GetCultureInfo("bg-BG"), ignoreCase: true)),
            dostavchici.Select(edin => edin.Name));

        await PoluchiAsync(scena, produkt, new { quantity = 2, supplierId = nov.Id });
        await PoluchiAsync(scena, produkt, new { quantity = 3 });

        var dvizheniya = (await scena.Admin.GetFromJsonAsync<StockMovementView[]>(
            $"/api/stock/{produkt.Variant}/movements"))!;

        Assert.Equal(
            [(3, null, null, null), (2, null, ime, null), (1, null, ime, null), (20, 41.20m, ime, "Фактура 1834"), (5, null, null, null)],
            dvizheniya.Select(edno => (edno.Quantity, edno.UnitCost, edno.SupplierName, edno.Reason)));
        Assert.All(dvizheniya, edno => Assert.Equal(PeroApiFactory.AdminImeyl, edno.UserEmail));
        await _fabrika.SkladatENaredAsync(produkt.Variant);
    }

    /// <summary>Двама въвеждат един нов доставчик в същия миг: един запис, две доставки.</summary>
    [Fact]
    public async Task Edin_nov_dostavchik_ednovremenno()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);

        for (var pat = 0; pat < 10; pat++)
        {
            var parvi = await scena.ProduktAsync(1);
            var vtori = await scena.ProduktAsync(1);
            var ime = $"Едновременен {Guid.NewGuid():N}";

            await Task.WhenAll(
                Task.Run(() => PoluchiAsync(scena, parvi, new { quantity = 4, newSupplierName = ime })),
                Task.Run(() => PoluchiAsync(scena, vtori, new { quantity = 4, newSupplierName = ime })));

            var dostavchici = await _fabrika.VBazataAsync(baza => baza.StockMovements
                .Where(red => red.Kind == StockMovementKind.Receipt
                    && (red.ProductVariantId == parvi.Variant || red.ProductVariantId == vtori.Variant))
                .Select(red => red.SupplierId)
                .ToListAsync());

            Assert.Equal(2, dostavchici.Count);
            Assert.NotNull(Assert.Single(dostavchici.Distinct()));
            await _fabrika.SkladatENaredAsync(parvi.Variant, vtori.Variant);
        }
    }

    [Fact]
    public async Task Dostavka_i_porachka_ednovremenno()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);

        for (var pat = 0; pat < 20; pat++)
        {
            var produkt = await scena.ProduktAsync(10);
            var kupuvach = await scena.KupuvachAsync((produkt.Variant, 3));
            var suma = await SkladScena.SumataAsync(kupuvach);

            var porachka = Task.Run(() => SkladScena.ZayaviAsync(kupuvach, suma));

            await Task.WhenAll(
                porachka,
                Task.Run(() => PoluchiAsync(scena, produkt, new { quantity = 20 })));

            Assert.True((await porachka).IsSuccessStatusCode);
            Assert.Equal(27, await scena.StockAsync(produkt.Variant));
            await _fabrika.SkladatENaredAsync(produkt.Variant);
        }
    }

    // --- Отказите ---------------------------------------------------------------------------

    [Theory]
    [InlineData("""{"quantity":0}""", "Quantity", "Броят е от 1 до 10 000.")]
    [InlineData("""{"quantity":-3}""", "Quantity", "Броят е от 1 до 10 000.")]
    [InlineData("""{"quantity":10001}""", "Quantity", "Броят е от 1 до 10 000.")]
    [InlineData("""{"quantity":1,"unitCost":0}""", "UnitCost", "Цената е по-голяма от нула, с най-много две цифри след запетаята.")]
    [InlineData("""{"quantity":1,"unitCost":-2}""", "UnitCost", "Цената е по-голяма от нула, с най-много две цифри след запетаята.")]
    [InlineData("""{"quantity":1,"unitCost":4.125}""", "UnitCost", "Цената е по-голяма от нула, с най-много две цифри след запетаята.")]
    [InlineData("""{"quantity":1,"newSupplierName":"#201"}""", "NewSupplierName", "Името е до 200 знака.")]
    [InlineData("""{"quantity":1,"note":"#501"}""", "Note", "До 500 знака.")]
    [InlineData("""{"quantity":1,"supplierId":"01990000-0000-7000-8000-000000000000","newSupplierName":"Нов"}""", "SupplierId", "Избери доставчик или напиши нов, не и двете.")]
    public Task Otkaz_na_dostavkata(string telo, string pole, string tekst) =>
        OtkazPoPoleAsync("receive", telo, pole, tekst);

    /// <summary>Преди тези правила дългата причина падаше в базата с 500.</summary>
    [Theory]
    [InlineData("adjust", """{"newStock":3,"reason":"#501"}""", "Reason", "До 500 знака.")]
    [InlineData("adjust", """{"newStock":100001,"reason":"Преброено"}""", "NewStock", "Количеството е от 0 до 100 000.")]
    [InlineData("write-off", """{"quantity":1,"reason":"#501"}""", "Reason", "До 500 знака.")]
    public Task Otkaz_na_drugite_dve(string deystvie, string telo, string pole, string tekst) =>
        OtkazPoPoleAsync(deystvie, telo, pole, tekst);

    [Fact]
    public async Task Nepoznat_dostavchik_i_variant_bez_sledene()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5);

        async Task OtkazAsync(string deystvie, object telo, HttpStatusCode sastoyanie, string kod, string tekst)
        {
            using var otgovor = await scena.Admin.PostAsJsonAsync(
                $"/api/stock/{produkt.Variant}/{deystvie}", telo);
            var otkaz = (await otgovor.ProblemAsync())!;

            Assert.Equal((sastoyanie, kod, tekst), (otgovor.StatusCode, otkaz.Code, otkaz.Title));
        }

        await OtkazAsync(
            "receive", new { quantity = 1, supplierId = Guid.CreateVersion7() },
            HttpStatusCode.BadRequest, "stock.supplier_not_found", "Няма такъв доставчик.");
        await OtkazAsync(
            "adjust", new { newStock = 4, reason = "Преброено", seenOnShelf = 9 },
            HttpStatusCode.Conflict, "stock.changed",
            "Наличността се промени, докато страницата стоеше отворена. На рафта трябва да има 5. Преброй пак.");

        await scena.BezSledeneAsync(produkt.Variant, StockStatus.InStock);

        foreach (var (deystvie, telo) in new (string, object)[]
        {
            ("receive", new { quantity = 1, newSupplierName = "Не бива да остане" }),
            ("adjust", new { newStock = 4, reason = "Преброено" }),
            ("write-off", new { quantity = 1, reason = "Счупена" }),
        })
        {
            await OtkazAsync(
                deystvie, telo, HttpStatusCode.Conflict, "stock.not_tracked",
                "Бройките на този продукт не се следят. Включи следенето от „Инвентар“.");
        }

        Assert.Equal(["Initial +5"], await scena.KnigataAsync(produkt.Variant));
        Assert.False(await _fabrika.VBazataAsync(baza =>
            baza.Suppliers.AnyAsync(edin => edin.Name == "Не бива да остане")));
    }

    // --- Помощници ------------------------------------------------------------------------------

    /// <summary>„#501“ в тялото е низ с толкова знака: иначе редът не се чете.</summary>
    private async Task OtkazPoPoleAsync(string deystvie, string telo, string pole, string tekst)
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5);
        var istinsko = JsonNode.Parse(telo)!.AsObject();

        foreach (var (ime, stoynost) in istinsko.ToList())
        {
            if (stoynost?.GetValueKind() == System.Text.Json.JsonValueKind.String
                && ((string)stoynost!).StartsWith('#'))
            {
                istinsko[ime] = new string('а', int.Parse(
                    ((string)stoynost!)[1..], System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        using var otgovor = await scena.Admin.PostAsJsonAsync(
            $"/api/stock/{produkt.Variant}/{deystvie}", istinsko);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var greshka = Assert.Single((await otgovor.ProblemAsync())!.Errors!);

        Assert.Equal(pole, greshka.Key);
        Assert.Equal([tekst], greshka.Value);
        Assert.Equal(["Initial +5"], await scena.KnigataAsync(produkt.Variant));
    }

    private static async Task<StockRow> PoluchiAsync(
        SkladScena scena, SkladProdukt produkt, object telo)
    {
        using var otgovor = await scena.Admin.PostAsJsonAsync(
            $"/api/stock/{produkt.Variant}/receive", telo);

        Assert.True(otgovor.IsSuccessStatusCode, await otgovor.Content.ReadAsStringAsync());

        return (await otgovor.Content.ReadFromJsonAsync<StockRow>())!;
    }

    private static async Task ZapishiAsync(
        SkladScena scena, SkladProdukt produkt, Action<JsonObject> promeni)
    {
        using var otgovor = await InventorySaveTests.ZapishiAsync(scena, produkt, promeni);

        Assert.True(otgovor.IsSuccessStatusCode, await otgovor.Content.ReadAsStringAsync());
    }

    private sealed record Dostavchik(Guid Id, string Name);
}
