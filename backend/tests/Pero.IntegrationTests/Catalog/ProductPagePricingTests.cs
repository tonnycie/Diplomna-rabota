using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Catalog;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Промоцията, каквато я вижда клиентът (Р202, Р203). Датите са спрямо сега и са
/// записани направо в базата: предметът е четенето, а и минало време не се
/// записва през API-то.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductPagePricingTests
{
    private const decimal Redovna = 65.45m;
    private const decimal Promo = 58.90m;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly PeroApiFactory _fabrika;

    public ProductPagePricingTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Deystvashta_s_kray_kazva_do_koga()
    {
        var kray = Sled(4);
        var (stranica, _, kolichka) = await VidyanoAsync(
            "cp1", new Zapis(Sled(-60), Redovna), new Zapis(Sled(-1), Redovna, Promo, Sled(-1), kray));

        Assert.Equal(Promo, stranica.Variant!.Price);
        Assert.Equal(Redovna, stranica.Variant.ReferencePrice);
        Assert.Equal(10, stranica.Variant.DiscountPercent);
        Assert.Equal(kray, stranica.Variant.SaleEndsAt);
        Assert.InRange(stranica.ServerNow, Sled(-1), DateTimeOffset.UtcNow.AddSeconds(1));
        Assert.Equal(Promo, kolichka);
    }

    [Fact]
    public async Task Deystvashta_bez_kray_nyama_do_koga()
    {
        var (stranica, _, kolichka) = await VidyanoAsync(
            "cp2", new Zapis(Sled(-60), Redovna), new Zapis(Sled(-1), Redovna, Promo));

        Assert.Equal(Promo, stranica.Variant!.Price);
        Assert.Equal(Redovna, stranica.Variant.ReferencePrice);
        Assert.Null(stranica.Variant.SaleEndsAt);
        Assert.Equal(Promo, kolichka);
    }

    /// <summary>Кога предстои намаление, не е публично: нито началото, нито краят, нито цената.</summary>
    [Fact]
    public async Task Nasrochenata_ne_se_vizhda_nikade_v_otgovora()
    {
        var nachalo = Sled(10);
        var kray = Sled(20);
        var (stranica, tyalo, kolichka) = await VidyanoAsync(
            "cp3", new Zapis(Sled(-60), Redovna), new Zapis(Sled(-1), Redovna, Promo, nachalo, kray));

        Assert.Equal(Redovna, stranica.Variant!.Price);
        Assert.Null(stranica.Variant.ReferencePrice);
        Assert.Null(stranica.Variant.SaleEndsAt);
        Assert.Equal(Redovna, kolichka);

        Assert.DoesNotContain(nachalo.ToString("yyyy-MM-dd"), tyalo);
        Assert.DoesNotContain(kray.ToString("yyyy-MM-dd"), tyalo);
        Assert.DoesNotContain("58.9", tyalo);
    }

    [Fact]
    public async Task Izteklata_vrashta_redovnata_cena_bez_zachertano()
    {
        var (stranica, _, kolichka) = await VidyanoAsync(
            "cp4",
            new Zapis(Sled(-60), Redovna),
            new Zapis(Sled(-10), Redovna, Promo, Sled(-10), Sled(-1)));

        Assert.Equal(Redovna, stranica.Variant!.Price);
        Assert.Null(stranica.Variant.ReferencePrice);
        Assert.Null(stranica.Variant.SaleEndsAt);
        Assert.Equal(Redovna, kolichka);
    }

    /// <summary>
    /// Сценарий 3: до преди шест дни пак е била 58,90, тоест не е намаление. Преди
    /// Р203 тук излизаше 65,45.
    /// </summary>
    [Fact]
    public async Task Vtori_period_na_sashtata_cena_e_bez_zachertano()
    {
        var (stranica, _, kolichka) = await VidyanoAsync(
            "cp5",
            new Zapis(Sled(-60), Redovna),
            new Zapis(Sled(-20), Redovna, Promo, Sled(-15), Sled(-6)),
            new Zapis(Sled(-4), Redovna, Promo, Sled(-1), Sled(9)));

        Assert.Equal(Promo, stranica.Variant!.Price);
        Assert.Null(stranica.Variant.ReferencePrice);
        Assert.Null(stranica.Variant.DiscountPercent);
        Assert.Equal(Promo, kolichka);
    }

    /// <summary>
    /// Сценарий 4: старата промоция е свършила сама, без нов ред, и оттогава важи
    /// редовната. Преди Р203 тук не излизаше нищо.
    /// </summary>
    [Fact]
    public async Task Nova_promociya_sled_iztekla_zachertava_redovnata()
    {
        var (stranica, _, kolichka) = await VidyanoAsync(
            "cp6",
            new Zapis(Sled(-80), Redovna),
            new Zapis(Sled(-65), Redovna, Promo, Sled(-50), Sled(-40)),
            new Zapis(Sled(-1), Redovna, 60m));

        Assert.Equal(60m, stranica.Variant!.Price);
        Assert.Equal(Redovna, stranica.Variant.ReferencePrice);
        Assert.Equal(60m, kolichka);
    }

    // --- Помощници ----------------------------------------------------------

    /// <summary>Какво е записано и кога. Последният запис е и сегашната цена.</summary>
    private sealed record Zapis(
        DateTimeOffset Koga,
        decimal Cena,
        decimal? Promo = null,
        DateTimeOffset? Ot = null,
        DateTimeOffset? Do = null);

    /// <summary>Цяла секунда, за да е моментът един и същ в базата и в отговора.</summary>
    private static DateTimeOffset Sled(int dni)
    {
        var sega = DateTimeOffset.UtcNow.AddDays(dni);

        return new DateTimeOffset(sega.Date.AddHours(sega.Hour), TimeSpan.Zero);
    }

    private async Task<(VitrinaProduktTyalo Stranica, string Tyalo, decimal Kolichka)> VidyanoAsync(
        string prefiks, params Zapis[] zapisi)
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await admin.OsnovaAsync(prefiks);
        var produkt = await admin.ProduktAsync(
            osnova, $"Промоция {prefiks}", $"{prefiks}-promociya", $"{prefiks}-SKU");

        await _fabrika.PublikuvayAsync(admin, produkt.Id);

        var variantId = await _fabrika.VBazataAsync(async baza =>
        {
            var variant = await baza.ProductVariants.SingleAsync(red => red.ProductId == produkt.Id);

            await baza.ProductPriceHistory
                .Where(red => red.ProductVariantId == variant.Id)
                .ExecuteDeleteAsync();

            foreach (var zapis in zapisi)
            {
                variant.SetPricing(zapis.Cena, zapis.Promo, new SalePeriod(zapis.Ot, zapis.Do));
                baza.ProductPriceHistory.Add(ProductPriceHistory.Of(variant, zapis.Koga, null));
            }

            await baza.SaveChangesAsync();

            return variant.Id;
        });

        var klient = await _fabrika.KlientSBiskvitkiAsync();
        var tyalo = await klient.GetStringAsync($"/api/catalog/product/{prefiks}-promociya");

        using var dobavyane = await klient.PostAsJsonAsync(
            "/api/cart/items", new { productVariantId = variantId, quantity = 1 });

        dobavyane.EnsureSuccessStatusCode();

        using var kolichka = JsonDocument.Parse(await klient.GetStringAsync("/api/cart"));

        return (
            JsonSerializer.Deserialize<VitrinaProduktTyalo>(tyalo, Json)!,
            tyalo,
            kolichka.RootElement.GetProperty("subtotal").GetDecimal());
    }
}
