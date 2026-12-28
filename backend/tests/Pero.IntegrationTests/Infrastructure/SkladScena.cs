using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Shipping;
using Pero.Domain.Stock;

namespace Pero.IntegrationTests.Infrastructure;

public sealed record SkladProdukt(Guid Id, Guid Variant, string Slug, string Sku);

public sealed record SkladPorachka(Guid Id, string Number);

/// <summary>
/// Пътят на бройките през истинското API: продукт, поръчка, обработка.
///
/// Всеки тест си прави СВОЙ вариант. Запазеното в поръчки участва в числата
/// (Р205), значи на общ вариант поръчките на един тест местят рафта на друг.
/// </summary>
public sealed class SkladScena
{
    private static readonly SemaphoreSlim Vrata = new(1, 1);
    private static ProduktOsnova? _osnova;
    private static (Guid Atribut, Guid Stoynost) _os;
    private static int _poreden;

    private readonly PeroApiFactory _fabrika;

    private SkladScena(PeroApiFactory fabrika, HttpClient admin)
    {
        _fabrika = fabrika;
        Admin = admin;
    }

    public HttpClient Admin { get; }

    public static async Task<SkladScena> VzemiAsync(PeroApiFactory fabrika)
    {
        var admin = await fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        await Vrata.WaitAsync();

        try
        {
            if (_osnova is null)
            {
                _os = await OsAsync(admin);
                _osnova = await admin.OsnovaAsync("inv");
            }
        }
        finally
        {
            Vrata.Release();
        }

        return new SkladScena(fabrika, admin);
    }

    public static ProduktOsnova Osnova => _osnova!;

    /// <summary>
    /// Публикуван продукт с един вариант и толкова бройки. С `etiket` вариантът
    /// има и ос, за местата, които показват кой вариант е.
    /// </summary>
    public async Task<SkladProdukt> ProduktAsync(
        int nalichnost,
        decimal cena = 60m,
        bool etiket = false)
    {
        var nomer = Interlocked.Increment(ref _poreden).ToString("0000", CultureInfo.InvariantCulture);
        var slug = $"inv-produkt-{nomer}";
        var sku = $"INV-{nomer}";

        var produkt = await Admin.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(
                Osnova, $"Складов {nomer}", slug, sku, cena, nalichnost));

        if (etiket)
        {
            using var matrica = await Admin.PostAsJsonAsync(
                $"/api/products/{produkt.Id}/variants/generate",
                new
                {
                    axes = new[] { new { attributeId = _os.Atribut, valueIds = new[] { _os.Stoynost } } },
                    skuPrefix = sku,
                });

            matrica.EnsureSuccessStatusCode();
            sku = $"{sku}-1";
        }

        await _fabrika.PublikuvayAsync(Admin, produkt.Id);

        return new SkladProdukt(produkt.Id, await _fabrika.VariantNaAsync(produkt.Id), slug, sku);
    }

    /// <summary>
    /// Следенето се сменя направо в базата: пътят през панела има свои тестове.
    /// </summary>
    public Task BezSledeneAsync(Guid variant, StockStatus status) =>
        _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.Id == variant)
            .ExecuteUpdateAsync(red => red
                .SetProperty(x => x.TrackStock, false)
                .SetProperty(x => x.StockStatus, status)));

    public Task PragAsync(Guid variant, int? prag) =>
        _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.Id == variant)
            .ExecuteUpdateAsync(red => red.SetProperty(x => x.LowStockThreshold, prag)));

    public Task<int> StockAsync(Guid variant) =>
        _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(red => red.Id == variant)
            .Select(red => red.Stock)
            .SingleAsync());

    /// <summary>„Вид промяна“ по реда на случването, например „Initial +10“.</summary>
    public async Task<string[]> KnigataAsync(Guid variant)
    {
        var redove = await _fabrika.VBazataAsync(baza => baza.StockMovements
            .AsNoTracking()
            .Where(red => red.ProductVariantId == variant)
            .OrderBy(red => red.CreatedAt)
            .Select(red => new { red.Kind, red.Quantity })
            .ToListAsync());

        return [.. redove.Select(red =>
            $"{red.Kind} {red.Quantity.ToString("+0;-0", CultureInfo.InvariantCulture)}")];
    }

    // --- Купувачът ----------------------------------------------------------

    /// <summary>Нов гост с тези неща в количката.</summary>
    public async Task<HttpClient> KupuvachAsync(params (Guid Variant, int Broy)[] redove)
    {
        var klient = await _fabrika.KlientSBiskvitkiAsync();

        foreach (var (variant, broy) in redove)
        {
            using var dobavyane = await klient.PostAsJsonAsync(
                "/api/cart/items", new { productVariantId = variant, quantity = broy });

            dobavyane.EnsureSuccessStatusCode();
        }

        return klient;
    }

    /// <summary>Сумата, която купувачът вижда на екрана.</summary>
    public static async Task<decimal> SumataAsync(HttpClient kupuvach)
    {
        var opcii = (await kupuvach.GetFromJsonAsync<Opcii>("/api/checkout/options"))!;

        return opcii.Subtotal
            + opcii.Shipping.Single(metod => metod.Code == ShippingCodes.DoAdres).Price;
    }

    public static Task<HttpResponseMessage> ZayaviAsync(
        HttpClient kupuvach,
        decimal suma,
        string? klyuch = null,
        string plashtane = PaymentCodes.NalozhenPlatezh,
        string? imeyl = null,
        string? kupon = null) =>
        kupuvach.PostAsJsonAsync("/api/orders", new
        {
            idempotencyKey = klyuch ?? Guid.NewGuid().ToString("N"),
            email = imeyl ?? $"inv-{Guid.NewGuid():N}@pero.test",
            phone = "0888 123 456",
            customerName = "Проба Складова",
            shippingCode = ShippingCodes.DoAdres,
            city = "София",
            street = "ул. Пробна 1",
            postalCode = "1000",
            paymentCode = plashtane,
            couponCode = kupon,
            wantsInvoice = false,
            acceptedTerms = true,
            expectedTotal = suma,
        });

    /// <summary>Поръчка, която трябва да мине.</summary>
    public async Task<SkladPorachka> PorachkaAsync(params (Guid Variant, int Broy)[] redove)
    {
        var kupuvach = await KupuvachAsync(redove);

        using var otgovor = await ZayaviAsync(kupuvach, await SumataAsync(kupuvach));

        Assert.True(
            otgovor.IsSuccessStatusCode,
            $"Поръчката падна: {await otgovor.Content.ReadAsStringAsync()}");

        return (await otgovor.Content.ReadFromJsonAsync<SkladPorachka>())!;
    }

    // --- Обработката --------------------------------------------------------

    public Task<HttpResponseMessage> SmeniAsync(Guid porachka, string kam, HttpClient? kato = null) =>
        (kato ?? Admin).PostAsJsonAsync(
            $"/api/orders/admin/{porachka}/status", new { status = kam, note = "Проба" });

    /// <summary>Минава през изброените състояния, всяко трябва да успее.</summary>
    public async Task MiniPrezAsync(Guid porachka, params string[] sastoyaniya)
    {
        foreach (var kam in sastoyaniya)
        {
            if (kam == "Shipped")
            {
                using var nomer = await Admin.PostAsJsonAsync(
                    $"/api/orders/admin/{porachka}/tracking", new { trackingNumber = "TR-1" });

                Assert.Equal(HttpStatusCode.OK, nomer.StatusCode);
            }

            using var otgovor = await SmeniAsync(porachka, kam);

            Assert.True(
                otgovor.IsSuccessStatusCode,
                $"{kam}: {await otgovor.Content.ReadAsStringAsync()}");
        }
    }

    private static async Task<(Guid, Guid)> OsAsync(HttpClient admin)
    {
        var atribut = await admin.SazdayAsync<AtributDetailTyalo>("/api/attributes", new
        {
            name = "Ос inv",
            slug = "inv-os",
            inputKind = "Select",
            isVariantAxis = true,
            isFilterable = true,
            helpText = "Какво значи това свойство за купувача.",
        });
        var stoynost = await admin.SazdayAsync<StoynostTyalo>(
            $"/api/attributes/{atribut.Id}/values", new { name = "Перо F", slug = "inv-f" });

        return (atribut.Id, stoynost.Id);
    }

    private sealed record Opcii(decimal Subtotal, Metod[] Shipping);

    private sealed record Metod(string Code, decimal Price);
}
