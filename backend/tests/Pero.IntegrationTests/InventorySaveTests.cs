using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Common;
using Pero.Domain.Orders;
using Pero.Domain.Stock;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// „Инвентар“ през `PUT /api/products/{id}` (Р208, Р210): всеки отказ от
/// договора, записът „всичко или нищо“ и включването на следенето.
/// </summary>
[Collection(ApiCollection.Ime)]
public class InventorySaveTests
{
    private const string Zapazeni =
        "Преброил си 2, а 3 са запазени в поръчки. Провери рафта или откажи поръчка.";

    private readonly PeroApiFactory _fabrika;

    public InventorySaveTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Отказите, ред по ред от договора ------------------------------------------

    /// <summary>
    /// Грешките по поле са с плоски имена, както при `pricing`: панелът ги търси
    /// по името на полето.
    /// </summary>
    [Theory]
    [InlineData("sku", "АБВГДАБВГДАБВГДАБВГДАБВГДАБВГДАБВГДАБВГДАБВГДАБВГДАБВГДАБВГДАБВГД", "Sku", "Кодът е до 64 знака.")]
    [InlineData("gtin", "350117948054", "Gtin", "Последната цифра не излиза. Провери баркода.")]
    [InlineData("gtin", "0-306-40615-2", "Gtin", "Баркодът е с 8, 12, 13 или 14 цифри. ISBN се пише с 13.")]
    [InlineData("gtin", "3501179480542", "Gtin", "Последната цифра не излиза. Провери баркода.")]
    [InlineData("mpn", "12345678901234567890123456789012345678901234567890123456789012345678901", "Mpn", "Номерът е до 70 знака.")]
    [InlineData("onShelf", -1, "OnShelf", "Количеството е от 0 до 100 000.")]
    [InlineData("onShelf", 100_001, "OnShelf", "Количеството е от 0 до 100 000.")]
    [InlineData("reason", "дълга", "Reason", "До 500 знака.")]
    [InlineData("lowStockThreshold", -1, "LowStockThreshold", "Прагът е нула или повече.")]
    [InlineData("expectedOn", "0027-01-15", "ExpectedOn", "Провери годината.")]
    [InlineData("expectedOn", "2101-01-15", "ExpectedOn", "Провери годината.")]
    public async Task Otkaz_po_pole(string pole, object stoynost, string imeNaPoleto, string tekst)
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(15);

        using var otgovor = await ZapishiAsync(scena, produkt, inventar =>
            inventar[pole] = stoynost switch
            {
                int chislo => chislo,
                "дълга" => new string('а', 501),
                _ => stoynost.ToString(),
            });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var greshka = Assert.Single((await otgovor.ProblemAsync())!.Errors!);

        Assert.Equal(imeNaPoleto, greshka.Key);
        Assert.Equal([tekst], greshka.Value);
        await _fabrika.SkladatENaredAsync(produkt.Variant);
    }

    /// <summary>Непознатият статус се гледа само без следене; числото от enum също е непознато.</summary>
    [Theory]
    [InlineData("Izcherpan")]
    [InlineData("1")]
    [InlineData(null)]
    public async Task Nepoznat_status(string? status)
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(15);

        using (var otgovor = await ZapishiAsync(scena, produkt, inventar =>
        {
            inventar["trackStock"] = false;
            inventar["stockStatus"] = status;
        }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

            var greshka = Assert.Single((await otgovor.ProblemAsync())!.Errors!);

            Assert.Equal("StockStatus", greshka.Key);
            Assert.Equal(["Избери „В наличност“ или „Изчерпан“."], greshka.Value);
        }

        using var sledeni = await ZapishiAsync(
            scena, produkt, inventar => inventar["stockStatus"] = status);

        Assert.Equal(HttpStatusCode.OK, sledeni.StatusCode);
    }

    [Fact]
    public async Task Zaeti_kod_i_barkod()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5);
        var drug = await scena.ProduktAsync(5);
        var imeto = (await scena.Admin.ProchetiProduktaAsync(drug.Id)).Name;

        await UspehAsync(scena, drug, inventar => inventar["gtin"] = "96385074");

        await OtkazAsync(
            scena, produkt, HttpStatusCode.Conflict, "product.sku_taken", null,
            inventar => inventar["sku"] = drug.Sku);
        await OtkazAsync(
            scena, produkt, HttpStatusCode.Conflict, "product.gtin_taken",
            $"Този баркод вече е на друг продукт: „{imeto}“.",
            inventar => inventar["gtin"] = "9638-5074");
    }

    [Fact]
    public async Task Otkazite_za_kolichestvoto()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(15);

        await scena.PorachkaAsync((produkt.Variant, 3));

        await OtkazAsync(
            scena, produkt, HttpStatusCode.BadRequest, "stock.reason_required",
            "Напиши защо променяш наличността.",
            inventar => (inventar["onShelf"], inventar["reason"]) = (14, " "));
        await OtkazAsync(
            scena, produkt, HttpStatusCode.Conflict, "stock.below_reserved", Zapazeni,
            inventar => (inventar["onShelf"], inventar["reason"]) = (2, "Преброено"));
        await OtkazAsync(
            scena, produkt, HttpStatusCode.Conflict, "stock.changed",
            "Наличността се промени, докато страницата стоеше отворена. На рафта трябва да има 15. Преброй пак.",
            inventar => (inventar["onShelf"], inventar["seenOnShelf"], inventar["reason"]) = (14, 20, "Преброено"));

        Assert.Equal(["Initial +15", "Order -3"], await scena.KnigataAsync(produkt.Variant));
    }

    /// <summary>
    /// Нова и отказана поръчка не сменят рафта, а изпращането го сменя: само
    /// тогава видяното вече не е вярно (Р205).
    /// </summary>
    [Fact]
    public async Task Raftat_e_drug_samo_sled_izprashtane()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(15);
        var porachka = await scena.PorachkaAsync((produkt.Variant, 3));
        var otkazana = await scena.PorachkaAsync((produkt.Variant, 2));

        await scena.MiniPrezAsync(otkazana.Id, OrderStatus.Otkazana);
        await UspehAsync(scena, produkt, inventar =>
            (inventar["onShelf"], inventar["seenOnShelf"], inventar["reason"]) = (14, 15, "Преброено"));

        await scena.MiniPrezAsync(porachka.Id, OrderStatus.Prieta, OrderStatus.Izpratena);
        await OtkazAsync(
            scena, produkt, HttpStatusCode.Conflict, "stock.changed", null,
            inventar => (inventar["onShelf"], inventar["seenOnShelf"], inventar["reason"]) = (13, 14, "Преброено"));
    }

    [Fact]
    public async Task Datata_e_minala_samo_ako_e_smenena()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(15);
        var dnes = ShopTime.DateOf(DateTimeOffset.UtcNow);
        var vchera = dnes.AddDays(-1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        await OtkazAsync(
            scena, produkt, HttpStatusCode.BadRequest, "product.expected_on_passed", "Датата вече е минала.",
            inventar => inventar["expectedOn"] = vchera);

        // Записана, преди да мине: останалите полета пак трябва да се сменят.
        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.Id == produkt.Variant)
            .ExecuteUpdateAsync(red => red.SetProperty(x => x.ExpectedOn, dnes.AddDays(-1))));
        await UspehAsync(scena, produkt, inventar =>
            (inventar["expectedOn"], inventar["mpn"]) = (vchera, "1904823"));
        await UspehAsync(scena, produkt, inventar => inventar["expectedOn"] =
            dnes.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task Produkt_s_varianti_ne_priema_inventar()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5, etiket: true);
        var vtori = Guid.CreateVersion7();

        await _fabrika.VBazataAsync(baza =>
        {
            var variant = new Domain.Catalog.ProductVariant
            {
                Id = vtori,
                ProductId = produkt.Id,
                AxisKey = "vtori",
                Price = 60m,
                Stock = 7,
                IsActive = true,
            };

            baza.ProductVariants.Add(variant);
            Application.Stock.StockLedger.DobaviNachalo(baza, variant, DateTimeOffset.UtcNow);

            return baza.SaveChangesAsync();
        });

        var detayl = await DetaylAsync(scena.Admin, produkt.Id);

        Assert.Null(detayl["inventory"]);
        Assert.Equal(
            """{"tracked":true,"state":"InStock","variantCount":2,"forSale":12,"reserved":0,"onShelf":12,"soldLast30Days":0,"expectedOn":null}""",
            detayl["stockSummary"]!.ToJsonString());

        await OtkazAsync(
            scena, produkt, HttpStatusCode.Conflict, "product.inventory_per_variant",
            "Продуктът има варианти. Презареди страницата.", _ => { });

        // Изключеният не се брои, както и в колоната „Наличност“ на списъка.
        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.Id == vtori)
            .ExecuteUpdateAsync(red => red.SetProperty(x => x.IsActive, false)));

        Assert.Equal(5, (int)(await DetaylAsync(scena.Admin, produkt.Id))["stockSummary"]!["forSale"]!);
    }

    // --- Записът ----------------------------------------------------------------------

    [Fact]
    public async Task Vsichko_se_zapisva_i_sashtite_stoynosti_ne_pishat_dvizhenie()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(15);
        var kod = $"{produkt.Sku}-N";

        await scena.PorachkaAsync((produkt.Variant, 3));

        void Noviyat(JsonObject inventar) => (
            inventar["sku"], inventar["gtin"], inventar["mpn"], inventar["onShelf"],
            inventar["seenOnShelf"], inventar["reason"], inventar["lowStockThreshold"],
            inventar["expectedOn"]) = (
            $" {kod} ", "978-0-306-40615-7", " 1904823 ", 14, 15, " Преброено в склада ", 5, "2099-01-15");

        var zapisan = await UspehAsync(scena, produkt, Noviyat);

        Assert.Equal(
            $$"""{"variantId":"{{produkt.Variant}}","sku":"{{kod}}","gtin":"9780306406157","mpn":"1904823","trackStock":true,"onShelf":14,"reserved":3,"forSale":11,"lowStockThreshold":5,"stockStatus":"OutOfStock","expectedOn":"2099-01-15"}""",
            zapisan["inventory"]!.ToJsonString());
        Assert.Equal(
            """{"tracked":true,"state":"InStock","variantCount":1,"forSale":11,"reserved":3,"onShelf":14,"soldLast30Days":3,"expectedOn":"2099-01-15"}""",
            zapisan["stockSummary"]!.ToJsonString());

        string[] kniga = ["Initial +15", "Order -3", "Adjustment -1"];

        Assert.Equal(kniga, await scena.KnigataAsync(produkt.Variant));

        await UspehAsync(scena, produkt, inventar =>
        {
            Noviyat(inventar);
            inventar["seenOnShelf"] = 14;
        });

        Assert.Equal(kniga, await scena.KnigataAsync(produkt.Variant));

        var red = await _fabrika.VBazataAsync(baza => baza.StockMovements
            .AsNoTracking()
            .SingleAsync(edin => edin.ProductVariantId == produkt.Variant && edin.Kind == "Adjustment"));

        Assert.Equal("Преброено в склада", red.Reason);
        Assert.Equal(PeroApiFactory.AdminImeyl, red.UserEmail);
        await _fabrika.SkladatENaredAsync(produkt.Variant);
    }

    [Fact]
    public async Task Bez_inventory_nishto_ot_nego_ne_se_pipa()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(15);

        await UspehAsync(scena, produkt, inventar =>
            (inventar["gtin"], inventar["mpn"], inventar["lowStockThreshold"], inventar["expectedOn"]) =
                ("4006381333931", "M-1", 5, "2099-01-15"));

        var predi = (await DetaylAsync(scena.Admin, produkt.Id))["inventory"]!.ToJsonString();
        var telo = await TyaloAsync(scena.Admin, produkt.Id);

        telo["name"] = "Само името";
        telo.Remove("inventory");

        using var otgovor = await scena.Admin.PutAsJsonAsync($"/api/products/{produkt.Id}", telo);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var sled = await DetaylAsync(scena.Admin, produkt.Id);

        Assert.Equal("Само името", (string)sled["name"]!);
        Assert.Equal(predi, sled["inventory"]!.ToJsonString());
        Assert.Equal(["Initial +15"], await scena.KnigataAsync(produkt.Variant));
    }

    /// <summary>
    /// Без `trackStock` полето би се прочело като „спри следенето“, а следенето
    /// не бива да пада от пропуснато поле.
    /// </summary>
    [Fact]
    public async Task Bez_trackStock_zayavkata_se_otkazva()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(15);

        using var otgovor = await ZapishiAsync(
            scena, produkt, inventar => inventar.Remove("trackStock"));

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.True((bool)(await DetaylAsync(scena.Admin, produkt.Id))["inventory"]!["trackStock"]!);
    }

    /// <summary>
    /// Името, цената и бройките са една заявка: отказ заради едно не бива да
    /// остави другите записани.
    /// </summary>
    [Fact]
    public async Task Vsichko_ili_nishto()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(15);
        var drug = await scena.ProduktAsync(1);

        var telo = await TyaloAsync(scena.Admin, produkt.Id);

        telo["name"] = "Ново име";
        telo["slug"] = $"{produkt.Slug}-nov";
        telo["pricing"] = new JsonObject { ["price"] = 70m };
        telo["inventory"]!["onShelf"] = 9;
        telo["inventory"]!["reason"] = "Преброено";
        telo["inventory"]!["sku"] = drug.Sku;

        var predi = (await DetaylAsync(scena.Admin, produkt.Id)).ToJsonString();

        using (var otkaz = await scena.Admin.PutAsJsonAsync($"/api/products/{produkt.Id}", telo))
        {
            Assert.Equal("product.sku_taken", (await otkaz.ProblemAsync())!.Code);
        }

        Assert.Equal(
            BezChasa(predi), BezChasa((await DetaylAsync(scena.Admin, produkt.Id)).ToJsonString()));
        Assert.Equal(["Initial +15"], await scena.KnigataAsync(produkt.Variant));
        Assert.Equal(0, await _fabrika.VBazataAsync(baza =>
            baza.UrlRedirects.CountAsync(red => red.FromPath.EndsWith(produkt.Slug))));

        // Зает адрес след годен инвентар: и движението не остава.
        telo["inventory"]!["sku"] = produkt.Sku;
        telo["slug"] = drug.Slug;

        using (var otkaz = await scena.Admin.PutAsJsonAsync($"/api/products/{produkt.Id}", telo))
        {
            Assert.Equal("taxonomy.slug_taken", (await otkaz.ProblemAsync())!.Code);
        }

        Assert.Equal(["Initial +15"], await scena.KnigataAsync(produkt.Variant));

        telo["slug"] = produkt.Slug;

        using var uspeh = await scena.Admin.PutAsJsonAsync($"/api/products/{produkt.Id}", telo);

        Assert.Equal(HttpStatusCode.OK, uspeh.StatusCode);

        var sled = await DetaylAsync(scena.Admin, produkt.Id);

        Assert.Equal(
            ("Ново име", 70m, 9),
            ((string)sled["name"]!, (decimal)sled["pricing"]!["price"]!, (int)sled["inventory"]!["onShelf"]!));
        await _fabrika.SkladatENaredAsync(produkt.Variant);
    }

    /// <summary>Двама служители дават един баркод едновременно: базата пуска единия.</summary>
    [Fact]
    public async Task Edin_barkod_ednovremenno()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);

        foreach (var (pole, kod, stoynosti) in new[]
        {
            ("gtin", "product.gtin_taken", new[] { "10012345678902", "0036000291452", "9780201379624" }),
            ("sku", "product.sku_taken", ["INV-EDIN-1", "INV-EDIN-2", "INV-EDIN-3"]),
        })
        foreach (var stoynost in stoynosti)
        {
            var parvi = await scena.ProduktAsync(5);
            var vtori = await scena.ProduktAsync(5);
            var otgovori = await Task.WhenAll(
                Task.Run(() => ZapishiAsync(scena, parvi, inventar => inventar[pole] = stoynost)),
                Task.Run(() => ZapishiAsync(scena, vtori, inventar => inventar[pole] = stoynost)));

            Assert.Single(otgovori, otgovor => otgovor.IsSuccessStatusCode);

            var otkaz = Assert.Single(otgovori, otgovor => !otgovor.IsSuccessStatusCode);

            Assert.Equal(HttpStatusCode.Conflict, otkaz.StatusCode);
            Assert.Equal(kod, (await otkaz.ProblemAsync())!.Code);
        }
    }

    // --- Следенето ------------------------------------------------------------------------

    [Fact]
    public async Task Vklyuchvaneto_iska_broyka_i_vrashta_statusa()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(28);

        var spryan = await UspehAsync(scena, produkt, inventar =>
        {
            inventar["trackStock"] = false;
            inventar["stockStatus"] = "InStock";

            // Без следене количеството и причината се пренебрегват, а прагът се пази.
            inventar["onShelf"] = -5;
            inventar["lowStockThreshold"] = 4;
        });

        Assert.Equal(
            $$"""{"variantId":"{{produkt.Variant}}","sku":"{{produkt.Sku}}","gtin":null,"mpn":null,"trackStock":false,"onShelf":null,"reserved":null,"forSale":null,"lowStockThreshold":4,"stockStatus":"InStock","expectedOn":null}""",
            spryan["inventory"]!.ToJsonString());
        Assert.Equal(
            """{"tracked":false,"state":"InStock","variantCount":1,"forSale":null,"reserved":null,"onShelf":null,"soldLast30Days":0,"expectedOn":null}""",
            spryan["stockSummary"]!.ToJsonString());

        await OtkazAsync(
            scena, produkt, HttpStatusCode.BadRequest, "product.stock_count_required",
            "Преброй бройките на рафта и въведи числото.",
            inventar => (inventar["trackStock"], inventar["onShelf"]) = (true, null));

        // Чакаща поръчка без движение: стоката ѝ още е на рафта и е преброена.
        await scena.PorachkaAsync((produkt.Variant, 3));
        await OtkazAsync(
            scena, produkt, HttpStatusCode.Conflict, "stock.below_reserved", Zapazeni,
            inventar => (inventar["trackStock"], inventar["onShelf"]) = (true, 2));

        Assert.False((bool)(await DetaylAsync(scena.Admin, produkt.Id))["inventory"]!["trackStock"]!);

        var vklyuchen = await UspehAsync(scena, produkt, inventar =>
            (inventar["trackStock"], inventar["onShelf"]) = (true, 10));

        Assert.Equal((10, 3, 7, "OutOfStock"), (
            (int)vklyuchen["inventory"]!["onShelf"]!,
            (int)vklyuchen["inventory"]!["reserved"]!,
            (int)vklyuchen["inventory"]!["forSale"]!,
            (string)vklyuchen["inventory"]!["stockStatus"]!));
        Assert.Equal(
            ["Initial +28", "Adjustment -18", "Order -3"], await scena.KnigataAsync(produkt.Variant));
        Assert.Equal("Следенето е включено", await _fabrika.VBazataAsync(baza => baza.StockMovements
            .Where(red => red.ProductVariantId == produkt.Variant && red.Kind == StockMovementKind.Adjustment)
            .Select(red => red.Reason)
            .SingleAsync()));
        await _fabrika.SkladatENaredAsync(produkt.Variant);
    }

    /// <summary>
    /// Колега включва следенето, докато друг отказва чакаща поръчка. Каквото и да
    /// е редът, бройките излизат, а базата не убива нито една от двете заявки.
    /// </summary>
    [Fact]
    public async Task Vklyuchvane_i_otkaz_ednovremenno()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var upravitel = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        for (var pat = 0; pat < 20; pat++)
        {
            var produkt = await scena.ProduktAsync(0);

            await scena.BezSledeneAsync(produkt.Variant, StockStatus.InStock);

            var porachka = await scena.PorachkaAsync((produkt.Variant, 5));
            var telo = await TyaloAsync(scena.Admin, produkt.Id);

            telo["inventory"]!["trackStock"] = true;
            telo["inventory"]!["onShelf"] = 22;

            var otgovori = await Task.WhenAll(
                Task.Run(() => scena.Admin.PutAsJsonAsync($"/api/products/{produkt.Id}", telo)),
                Task.Run(() => scena.SmeniAsync(porachka.Id, OrderStatus.Otkazana, upravitel)));

            foreach (var otgovor in otgovori)
            {
                Assert.True(
                    otgovor.IsSuccessStatusCode,
                    $"Път {pat}: {await otgovor.Content.ReadAsStringAsync()}");
            }

            Assert.Equal(22, await scena.StockAsync(produkt.Variant));
            await _fabrika.SkladatENaredAsync(produkt.Variant);
        }
    }

    // --- „Продадени за 30 дни“ и ролите ------------------------------------------------------

    [Fact]
    public async Task Prodadenite_sa_bez_otkazanite_i_bez_starite()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(50);

        await scena.PorachkaAsync((produkt.Variant, 4));

        var otkazana = await scena.PorachkaAsync((produkt.Variant, 5));
        var stara = await scena.PorachkaAsync((produkt.Variant, 6));

        await scena.MiniPrezAsync(otkazana.Id, OrderStatus.Otkazana);
        await _fabrika.VBazataAsync(baza => baza.Orders
            .Where(red => red.Id == stara.Id)
            .ExecuteUpdateAsync(red => red.SetProperty(
                x => x.CreatedAt, DateTimeOffset.UtcNow.AddDays(-31))));

        Assert.Equal(4, (int)(await DetaylAsync(scena.Admin, produkt.Id))["stockSummary"]!["soldLast30Days"]!);
    }

    /// <summary>
    /// Р209: доставната цена е само под политика `Orders`. Редакторът чете
    /// продукта, но нито един отговор към него не носи цената или доставчика.
    /// </summary>
    [Fact]
    public async Task Redaktorat_ne_vizhda_dostavna_cena_nikade()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(5);
        var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);
        var dostavchik = $"Таен {Guid.NewGuid():N}";

        using (var dostavka = await scena.Admin.PostAsJsonAsync(
            $"/api/stock/{produkt.Variant}/receive",
            new { quantity = 3, unitCost = 7413.29m, newSupplierName = dostavchik }))
        {
            Assert.Equal(HttpStatusCode.OK, dostavka.StatusCode);
        }

        foreach (var pat in new[]
        {
            "/api/stock", $"/api/stock/{produkt.Variant}/movements", "/api/stock/low", "/api/suppliers",
        })
        {
            using var otkazan = await redaktor.GetAsync(pat);

            Assert.Equal(HttpStatusCode.Forbidden, otkazan.StatusCode);
        }

        using (var poluchavane = await redaktor.PostAsJsonAsync(
            $"/api/stock/{produkt.Variant}/receive", new { quantity = 1 }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, poluchavane.StatusCode);
        }

        foreach (var pat in new[]
        {
            $"/api/products/{produkt.Id}",
            $"/api/products/{produkt.Id}/variants",
            $"/api/products?search={produkt.Sku}",
            $"/api/catalog/product/{produkt.Slug}",
            $"/produkt/{produkt.Slug}",
        })
        {
            var tyalo = await redaktor.GetStringAsync(pat);

            // С десетичния знак: голото „7413“ се среща и в случаен GUID
            // („…37ed85741349“) и тестът падаше от време на време (Д53).
            // Изписванията са на JSON и на българската страница (с обикновен и
            // с твърд интервал); в GUID няма точка, запетая или интервал.
            foreach (var cena in new[] { "7413.29", "7413,29", "7 413,29", "7\u00A0413,29" })
            {
                Assert.DoesNotContain(cena, tyalo, StringComparison.Ordinal);
            }

            Assert.DoesNotContain("unitCost", tyalo, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(dostavchik, tyalo, StringComparison.Ordinal);
        }

        // И дневникът: той е под друга политика, макар и по-тясна.
        var dnevnik = await scena.Admin.GetStringAsync(
            $"/api/audit?action=order.stock_received&entityId={produkt.Variant}");

        Assert.Contains("order.stock_received", dnevnik, StringComparison.Ordinal);
        Assert.DoesNotContain("7413.29", dnevnik, StringComparison.Ordinal);
    }

    // --- Помощници -------------------------------------------------------------------------------

    private static async Task<JsonObject> DetaylAsync(HttpClient klient, Guid id) =>
        (await klient.GetFromJsonAsync<JsonObject>($"/api/products/{id}"))!;

    /// <summary>
    /// Тялото, което праща панелът: записаното, с непипан инвентар. Тестът сменя
    /// само своето.
    /// </summary>
    private static async Task<JsonObject> TyaloAsync(HttpClient klient, Guid id)
    {
        var telo = await DetaylAsync(klient, id);

        if (telo["inventory"] is JsonObject inventar)
        {
            foreach (var chuzhdo in new[] { "variantId", "reserved", "forSale" })
            {
                inventar.Remove(chuzhdo);
            }

            inventar["onShelf"] = null;
            inventar["seenOnShelf"] = null;
            inventar["reason"] = null;
        }
        else
        {
            telo["inventory"] = new JsonObject { ["sku"] = "X", ["trackStock"] = true };
        }

        telo["pricing"] = null;
        telo["sortOrder"] = null;

        return telo;
    }

    internal static async Task<HttpResponseMessage> ZapishiAsync(
        SkladScena scena, SkladProdukt produkt, Action<JsonObject> promeni)
    {
        var telo = await TyaloAsync(scena.Admin, produkt.Id);

        promeni(telo["inventory"]!.AsObject());

        return await scena.Admin.PutAsJsonAsync($"/api/products/{produkt.Id}", telo);
    }

    private static async Task<JsonObject> UspehAsync(
        SkladScena scena, SkladProdukt produkt, Action<JsonObject> promeni)
    {
        using var otgovor = await ZapishiAsync(scena, produkt, promeni);

        Assert.True(otgovor.IsSuccessStatusCode, await otgovor.Content.ReadAsStringAsync());

        return (await otgovor.Content.ReadFromJsonAsync<JsonObject>())!;
    }

    private static async Task OtkazAsync(
        SkladScena scena,
        SkladProdukt produkt,
        HttpStatusCode sastoyanie,
        string kod,
        string? tekst,
        Action<JsonObject> promeni)
    {
        using var otgovor = await ZapishiAsync(scena, produkt, promeni);

        Assert.Equal(sastoyanie, otgovor.StatusCode);

        var otkaz = (await otgovor.ProblemAsync())!;

        Assert.Equal(kod, otkaz.Code);

        if (tekst is not null)
        {
            Assert.Equal(tekst, otkaz.Title);
        }
    }

    /// <summary>Часът на сървъра е различен при всяко четене.</summary>
    private static string BezChasa(string json)
    {
        var telo = JsonNode.Parse(json)!.AsObject();

        telo.Remove("serverNow");

        return telo.ToJsonString();
    }
}
