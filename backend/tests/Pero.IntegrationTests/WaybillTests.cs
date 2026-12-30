using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Orders;
using Pero.Domain.Shipping;
using Pero.IntegrationTests.Infrastructure;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests;

/// <summary>
/// PDF товарителницата (Р235, Етап 4): издава се ВЕДНЪЖ, записва се през
/// `IOrderDocumentStorage` с ред в `OrderDocument`, и работи и за офисна
/// поръчка без адрес.
/// </summary>
[Collection(ApiCollection.Ime)]
public class WaybillTests
{
    private readonly PeroApiFactory _fabrika;

    public WaybillTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    /// <summary>
    /// Критерий 8: 200 + application/pdf + точно ЕДИН ред Waybill след две
    /// натискания.
    /// </summary>
    [Fact]
    public async Task Tovaritelnicata_se_izdava_tochno_vednazh()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        using var parvo = await admin.GetAsync($"/api/orders/admin/{napravena.Id}/waybill");

        Assert.Equal(HttpStatusCode.OK, parvo.StatusCode);
        Assert.Equal("application/pdf", parvo.Content.Headers.ContentType?.MediaType);

        var pdf = await parvo.Content.ReadAsByteArrayAsync();

        // Магическите байтове: PDF е PDF, не HTML страница с грешка.
        Assert.True(pdf.Length > 500);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf[..4]));

        Assert.Equal(1, await BroyDokumentiAsync(napravena.Id));

        using var vtoro = await admin.GetAsync($"/api/orders/admin/{napravena.Id}/waybill");

        Assert.Equal(HttpStatusCode.OK, vtoro.StatusCode);

        // Второто искане връща ЗАПИСАНИЯ файл — байт по байт същия.
        Assert.Equal(pdf, await vtoro.Content.ReadAsByteArrayAsync());
        Assert.Equal(1, await BroyDokumentiAsync(napravena.Id));

        // Редът носи кой го е поискал (одитната следа на документа).
        var zapis = await _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .OrderDocuments
                .AsNoTracking()
                .SingleAsync(red => red.OrderId == napravena.Id));

        Assert.Equal(OrderDocumentKind.Tovaritelnica, zapis.Kind);
        Assert.Equal(PeroApiFactory.AdminImeyl, zapis.UserEmail);
        Assert.True(OrderDocumentPaths.IsSafe(zapis.StoredPath));

        // Товарителницата е документ НА пратка (Р181): първото издаване я
        // ражда, когато я няма, и редът сочи към нея.
        Assert.NotNull(zapis.ShipmentId);
    }

    /// <summary>Поръчка само с офис (без улица и град) пак получава документ.</summary>
    [Fact]
    public async Task Ofisna_porachka_bez_adres_pak_poluchava_tovaritelnica()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);
        var napravena = await PorachayAsync();

        // Поръчката става „до офис“ направо в базата: потокът на чекаута не е
        // предметът на теста, а формата на данните е същата.
        await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();
            var red = await baza.Orders.FirstAsync(zapis => zapis.Id == napravena.Id);

            red.OfficeLabel = "Еконт „Руски“ — бул. Руски 15";
            red.City = null;
            red.Street = null;
            red.PostalCode = null;

            await baza.SaveChangesAsync();
        });

        using var otgovor = await admin.GetAsync($"/api/orders/admin/{napravena.Id}/waybill");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Equal("application/pdf", otgovor.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Nesashtestvuvashta_porachka_dava_404()
    {
        var admin = await KatoAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await admin.GetAsync(
            $"/api/orders/admin/{Guid.CreateVersion7()}/waybill");

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
    }

    // --- Помощници -----------------------------------------------------------------

    private Task<int> BroyDokumentiAsync(Guid porachka) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .OrderDocuments
                .AsNoTracking()
                .CountAsync(red =>
                    red.OrderId == porachka && red.Kind == OrderDocumentKind.Tovaritelnica));

    private async Task<HttpClient> KatoAsync(string imeyl)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", sesiya.AccessToken);

        return klient;
    }

    private async Task<NapravenaPorachka> PorachayAsync()
    {
        var variant = await VariantAsync(50);
        var kupuvach = await _fabrika.KlientSBiskvitkiAsync();
        var imeyl = $"waybill-{Guid.NewGuid():N}@pero.test";

        using var dobavyane = await kupuvach.PostAsJsonAsync(
            "/api/cart/items",
            new { productVariantId = variant, quantity = 1 });

        dobavyane.EnsureSuccessStatusCode();

        using var opcii = await kupuvach.GetAsync("/api/checkout/options");

        opcii.EnsureSuccessStatusCode();

        var izbor = (await opcii.Content.ReadFromJsonAsync<OpciiTyalo>())!;

        var ochakvano = izbor.Subtotal
            + izbor.Shipping.Single(metod => metod.Code == ShippingCodes.DoAdres).Price;

        using var otgovor = await kupuvach.PostAsJsonAsync("/api/orders", new
        {
            idempotencyKey = Guid.NewGuid().ToString("N"),
            email = imeyl,
            phone = "0888 123 456",
            customerName = "Татяна Товарителницова",
            shippingCode = ShippingCodes.DoAdres,
            courierOfficeId = (Guid?)null,
            city = "София",
            street = "ул. Пробна 1",
            postalCode = "1000",
            note = (string?)null,
            paymentCode = PaymentCodes.NalozhenPlatezh,
            couponCode = (string?)null,
            wantsInvoice = false,
            companyName = (string?)null,
            vatNumber = (string?)null,
            companyDetails = (string?)null,
            acceptedTerms = true,
            expectedTotal = ochakvano,
        });

        if (!otgovor.IsSuccessStatusCode)
        {
            var problem = await otgovor.ProblemAsync();

            Assert.Fail($"Поръчката падна: {problem?.Code} — {problem?.Title}");
        }

        var tyalo = (await otgovor.Content.ReadFromJsonAsync<PorachkaTyalo>())!;

        return new NapravenaPorachka(tyalo.Id, tyalo.Number);
    }

    private async Task<Guid> VariantAsync(int nalichnost)
    {
        var scena = await ProduktScenata.Vzemi(_fabrika);

        return await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var variant = await baza.ProductVariants
                .FirstAsync(red => red.Sku == scena.SkuCherenEF);

            variant.Stock = nalichnost;

            await baza.SaveChangesAsync();

            return variant.Id;
        });
    }

    private record NapravenaPorachka(Guid Id, string Number);

    private record PorachkaTyalo(Guid Id, string Number, string Token);

    private record OpciiTyalo(decimal Subtotal, IReadOnlyList<MetodTyalo> Shipping);

    private record MetodTyalo(string Code, decimal Price);
}
