using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Shipping;
using Pero.Domain.Stock;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Доставната цена и платеното на куриера (задача „… „Печалба““, Етап 7, Р325–Р327,
/// Р330): средната при получена стока, ръчната цена, методът, поръчката, детайлът и
/// това, че числата не излизат извън политика `Orders`.
/// </summary>
[Collection(ApiCollection.Ime)]
public class DostavnaCenaTests
{
    private readonly PeroApiFactory _fabrika;

    public DostavnaCenaTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Poluchenata_stoka_s_cena_smyata_srednata()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(20);

        await PoluchiAsync(scena.Admin, produkt.Variant, 10, 46.00m);

        // Без сегашна цена новата е платената.
        Assert.Equal(46.0000m, await CenaAsync(produkt.Variant));

        await ZadayAsync(scena.Admin, produkt.Variant, 40.00m);

        // 30 налични по 40,00 и 10 получени по 46,00 → 41,5000.
        await PoluchiAsync(scena.Admin, produkt.Variant, 10, 46.00m);

        Assert.Equal(41.5000m, await CenaAsync(produkt.Variant));

        // Без цена — не се сменя; корекцията и отписването — също.
        await PoluchiAsync(scena.Admin, produkt.Variant, 5, null);

        using (var korekciya = await scena.Admin.PostAsJsonAsync(
            $"/api/stock/{produkt.Variant}/adjust", new { newStock = 12, reason = "Преброено" }))
        {
            Assert.Equal(HttpStatusCode.OK, korekciya.StatusCode);
        }

        using (var otpis = await scena.Admin.PostAsJsonAsync(
            $"/api/stock/{produkt.Variant}/write-off", new { quantity = 2, reason = "Счупено" }))
        {
            Assert.Equal(HttpStatusCode.OK, otpis.StatusCode);
        }

        Assert.Equal(41.5000m, await CenaAsync(produkt.Variant));
    }

    [Fact]
    public async Task Rachnata_cena_se_chete_pishe_i_chisti()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(3);

        var prazna = (await scena.Admin.GetFromJsonAsync<JsonObject>($"/api/stock/{produkt.Variant}/cost"))!;

        Assert.Equal(["productVariantId", "costPrice"], prazna.Select(pole => pole.Key));
        Assert.Null(prazna["costPrice"]);

        var zapisana = await ZadayAsync(scena.Admin, produkt.Variant, 42.00m);

        Assert.Equal(42.00m, (decimal)zapisana["costPrice"]!);

        var izchistena = await ZadayAsync(scena.Admin, produkt.Variant, null);

        Assert.Null(izchistena["costPrice"]);

        // Дневникът: действието, без числото.
        var redove = await _fabrika.VBazataAsync(baza => baza.AuditLogs.AsNoTracking()
            .Where(red => red.EntityId == produkt.Variant.ToString() && red.Action == "order.cost_changed")
            .Select(red => red.Changes)
            .ToListAsync());

        Assert.Equal(2, redove.Count);
        Assert.All(redove, promeni => Assert.DoesNotContain("42", promeni ?? string.Empty, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1000000.01")]
    [InlineData("1.999")]
    public async Task Loshata_cena_se_otkazva(string cena)
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(3);

        using var otgovor = await scena.Admin.PutAsJsonAsync(
            $"/api/stock/{produkt.Variant}/cost",
            new { costPrice = decimal.Parse(cena, System.Globalization.CultureInfo.InvariantCulture) });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("stock.invalid_cost", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Bez_sledene_rachnata_cena_e_edinstveniyat_nachin()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(3);

        await scena.BezSledeneAsync(produkt.Variant, StockStatus.InStock);

        using (var poluchena = await scena.Admin.PostAsJsonAsync(
            $"/api/stock/{produkt.Variant}/receive", new { quantity = 2, unitCost = 5.00m }))
        {
            Assert.Equal(HttpStatusCode.Conflict, poluchena.StatusCode);
            Assert.Equal(StockMovementCodes.NotTracked, (await poluchena.ProblemAsync())?.Code);
        }

        Assert.Equal(7.00m, (decimal)(await ZadayAsync(scena.Admin, produkt.Variant, 7.00m))["costPrice"]!);
    }

    [Fact]
    public async Task Upravitelyat_mozhe_a_redaktorat_ne()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(3);
        var upravitel = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);

        using (var mozhe = await upravitel.PutAsJsonAsync($"/api/stock/{produkt.Variant}/cost", new { costPrice = 3.00m }))
        {
            Assert.Equal(HttpStatusCode.OK, mozhe.StatusCode);
        }

        using var chete = await redaktor.GetAsync($"/api/stock/{produkt.Variant}/cost");
        using var pishe = await redaktor.PutAsJsonAsync($"/api/stock/{produkt.Variant}/cost", new { costPrice = 3.00m });

        Assert.Equal(HttpStatusCode.Forbidden, chete.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, pishe.StatusCode);
    }

    [Fact]
    public async Task Skladat_pokazva_i_filtrira_po_dostavna_cena()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var sCena = await scena.ProduktAsync(3);
        var bezCena = await scena.ProduktAsync(3);

        await ZadayAsync(scena.Admin, sCena.Variant, 12.34m);

        var vsichki = (await scena.Admin.GetFromJsonAsync<JsonObject>($"/api/stock?q={sCena.Sku}"))!;
        var red = vsichki["items"]!.AsArray().Single(element => (Guid)element!["productVariantId"]! == sCena.Variant)!;

        Assert.Equal(12.34m, (decimal)red["costPrice"]!);

        async Task<List<Guid>> BezCenaAsync(string sku) =>
            (await scena.Admin.GetFromJsonAsync<JsonObject>($"/api/stock?withoutCost=true&q={sku}"))!["items"]!
                .AsArray()
                .Select(element => (Guid)element!["productVariantId"]!)
                .ToList();

        Assert.Contains(bezCena.Variant, await BezCenaAsync(bezCena.Sku));
        Assert.DoesNotContain(sCena.Variant, await BezCenaAsync(sCena.Sku));
    }

    /// <summary>
    /// Поръчката преписва доставната цена във всеки ред и платеното на куриера от
    /// метода; по-късна доставка не сменя преписаното (Р327).
    /// </summary>
    [Fact]
    public async Task Porachkata_prepisva_cenata_i_kuriera()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(10, cena: 30m);
        var predishen = await KurierNaAdresAsync(3.20m);

        try
        {
            await ZadayAsync(scena.Admin, produkt.Variant, 12.00m);

            var porachka = await PorachayAsync(produkt.Variant);

            await PoluchiAsync(scena.Admin, produkt.Variant, 10, 20.00m);

            var (kurier, redove) = await _fabrika.VBazataAsync(async baza =>
            {
                var red = await baza.Orders.AsNoTracking().Include(pole => pole.Items).SingleAsync(pole => pole.Number == porachka);

                return (red.CourierCost, red.Items.Select(item => item.UnitCost).ToList());
            });

            Assert.Equal(3.20m, kurier);
            Assert.Equal([12.0000m], redove);

            // Детайлът в панела го показва и го сменя — върнатата пратка струва повече.
            var id = await _fabrika.VBazataAsync(baza => baza.Orders.Where(pole => pole.Number == porachka).Select(pole => pole.Id).SingleAsync());
            var detayl = (await scena.Admin.GetFromJsonAsync<JsonObject>($"/api/orders/admin/{id}"))!;

            Assert.Equal(3.20m, (decimal)detayl["dostavka"]!["courierCost"]!);

            using (var smyana = await scena.Admin.PostAsJsonAsync($"/api/orders/admin/{id}/courier-cost", new { courierCost = 6.40m }))
            {
                Assert.Equal(HttpStatusCode.OK, smyana.StatusCode);
                Assert.Equal(6.40m, (decimal)(await smyana.Content.ReadFromJsonAsync<JsonObject>())!["dostavka"]!["courierCost"]!);
            }

            using (var losha = await scena.Admin.PostAsJsonAsync($"/api/orders/admin/{id}/courier-cost", new { courierCost = 1000m }))
            {
                Assert.Equal(HttpStatusCode.BadRequest, losha.StatusCode);
                Assert.Equal("order.invalid_courier_cost", (await losha.ProblemAsync())?.Code);
            }

            var dnevnik = await _fabrika.VBazataAsync(baza => baza.AuditLogs.AsNoTracking()
                .Where(red => red.EntityId == id.ToString() && red.Action == "order.courier_cost")
                .Select(red => red.Changes)
                .ToListAsync());

            Assert.Single(dnevnik);
            Assert.DoesNotContain("6.4", dnevnik[0] ?? string.Empty, StringComparison.Ordinal);
        }
        finally
        {
            await KurierNaAdresAsync(predishen);
        }
    }

    [Fact]
    public async Task Metodat_priema_platenoto_na_kuriera()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var kod = $"dc-{Guid.NewGuid():N}"[..14];

        using var sazdaden = await admin.PostAsJsonAsync("/api/shipping/methods", new
        {
            code = kod,
            name = "С куриер",
            description = (string?)null,
            carrier = (string?)null,
            price = 2.00m,
            freeOver = (decimal?)null,
            leadTimeDaysMin = 1,
            leadTimeDaysMax = 1,
            requiresOffice = false,
            isActive = false,
            sortOrder = 90,
            courierCost = 3.20m,
        });

        Assert.Equal(HttpStatusCode.Created, sazdaden.StatusCode);

        var metod = (await sazdaden.Content.ReadFromJsonAsync<JsonObject>())!;

        try
        {
            Assert.Equal(3.20m, (decimal)metod["courierCost"]!);

            using var losh = await admin.PutAsJsonAsync($"/api/shipping/methods/{(Guid)metod["id"]!}", new
            {
                code = kod,
                name = "С куриер",
                price = 2.00m,
                leadTimeDaysMin = 1,
                leadTimeDaysMax = 1,
                isActive = false,
                sortOrder = 90,
                courierCost = 1000m,
            });

            Assert.Equal(HttpStatusCode.BadRequest, losh.StatusCode);
            Assert.True((await losh.ProblemAsync())?.Errors?.ContainsKey("CourierCost"));
        }
        finally
        {
            await _fabrika.VBazataAsync(baza => baza.ShippingMethods.Where(red => red.Code == kod).ExecuteDeleteAsync());
        }
    }

    /// <summary>
    /// Доставната цена и куриерът не излизат в магазина, в отговор към клиент и при
    /// редактора (Р330).
    /// </summary>
    [Fact]
    public async Task Cenata_i_kuriert_ne_izlizat_izvan_orders()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var produkt = await scena.ProduktAsync(10, cena: 30m);
        var predishen = await KurierNaAdresAsync(8.76m);

        try
        {
            await ZadayAsync(scena.Admin, produkt.Variant, 7654.32m);

            var klient = await KolichkaAsync(produkt.Variant);
            var tela = new List<string>
            {
                await klient.GetStringAsync("/api/cart"),
                await klient.GetStringAsync("/api/checkout/options"),
            };

            var nomer = await PorachayAsync(produkt.Variant);
            var token = await _fabrika.VBazataAsync(baza => baza.Orders.Where(red => red.Number == nomer).Select(red => red.AccessToken).SingleAsync());
            var gost = await _fabrika.KlientAsync();
            var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);

            tela.Add(await gost.GetStringAsync($"/api/orders/{nomer}?token={token}"));
            tela.Add(await gost.GetStringAsync($"/api/catalog/product/{produkt.Slug}"));
            tela.Add(await gost.GetStringAsync($"/produkt/{produkt.Slug}"));
            tela.Add(await redaktor.GetStringAsync($"/api/products/{produkt.Id}"));

            foreach (var tyalo in tela)
            {
                Assert.DoesNotContain("costPrice", tyalo, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("courierCost", tyalo, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("unitCost", tyalo, StringComparison.OrdinalIgnoreCase);

                foreach (var chislo in new[] { "7654.32", "7654,32", "7 654,32", "7\u00A0654,32", "8.76", "8,76" })
                {
                    Assert.DoesNotContain(chislo, tyalo, StringComparison.Ordinal);
                }
            }
        }
        finally
        {
            await KurierNaAdresAsync(predishen);
        }
    }

    // --- Помощници ------------------------------------------------------------------

    private async Task PoluchiAsync(HttpClient admin, Guid variant, int broy, decimal? cena)
    {
        using var otgovor = await admin.PostAsJsonAsync($"/api/stock/{variant}/receive", new { quantity = broy, unitCost = cena });

        Assert.True(otgovor.IsSuccessStatusCode, await otgovor.Content.ReadAsStringAsync());
    }

    private static async Task<JsonObject> ZadayAsync(HttpClient admin, Guid variant, decimal? cena)
    {
        using var otgovor = await admin.PutAsJsonAsync($"/api/stock/{variant}/cost", new { costPrice = cena });

        Assert.True(otgovor.IsSuccessStatusCode, await otgovor.Content.ReadAsStringAsync());

        return (await otgovor.Content.ReadFromJsonAsync<JsonObject>())!;
    }

    private Task<decimal?> CenaAsync(Guid variant) =>
        _fabrika.VBazataAsync(baza => baza.ProductVariants.Where(red => red.Id == variant).Select(red => red.CostPrice).SingleAsync());

    /// <summary>Слага платеното на куриера на вградения „До адрес“ и връща предишното — за `finally`.</summary>
    private Task<decimal?> KurierNaAdresAsync(decimal? kurier) =>
        _fabrika.VBazataAsync(async baza =>
        {
            var metod = await baza.ShippingMethods.SingleAsync(red => red.Code == ShippingCodes.DoAdres);
            var predishen = metod.CourierCost;

            metod.CourierCost = kurier;
            await baza.SaveChangesAsync();

            return predishen;
        });

    private async Task<HttpClient> KolichkaAsync(Guid variant)
    {
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        using var otgovor = await klient.PostAsJsonAsync("/api/cart/items", new { productVariantId = variant, quantity = 1 });

        otgovor.EnsureSuccessStatusCode();

        return klient;
    }

    private async Task<string> PorachayAsync(Guid variant)
    {
        var klient = await KolichkaAsync(variant);
        var opcii = (await klient.GetFromJsonAsync<JsonObject>("/api/checkout/options"))!;
        var obshto = (decimal)opcii["shipping"]!.AsArray().Single(red => (string)red!["code"]! == ShippingCodes.DoAdres)!["total"]!;

        using var otgovor = await klient.PostAsJsonAsync("/api/orders", new
        {
            idempotencyKey = Guid.NewGuid().ToString("N"),
            email = $"cena-{Guid.NewGuid():N}@pero.test",
            phone = "0888 123 456",
            customerName = "Цена Ценова",
            shippingCode = ShippingCodes.DoAdres,
            courierOfficeId = (Guid?)null,
            city = "София",
            street = "ул. Раковски 12",
            postalCode = "1000",
            note = (string?)null,
            paymentCode = PaymentCodes.BankovPrevod,
            couponCode = (string?)null,
            wantsInvoice = false,
            companyName = (string?)null,
            vatNumber = (string?)null,
            companyDetails = (string?)null,
            acceptedTerms = true,
            expectedTotal = obshto,
        });

        Assert.True(otgovor.IsSuccessStatusCode, await otgovor.Content.ReadAsStringAsync());

        using var dokument = JsonDocument.Parse(await otgovor.Content.ReadAsStringAsync());

        return dokument.RootElement.GetProperty("number").GetString()!;
    }
}
