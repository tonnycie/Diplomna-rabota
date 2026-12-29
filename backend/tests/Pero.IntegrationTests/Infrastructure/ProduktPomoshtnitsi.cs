using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Catalog;
using Pero.Infrastructure.Persistence;

namespace Pero.IntegrationTests.Infrastructure;

/// <summary>Категория и марка: продукт без тях не съществува.</summary>
public sealed record ProduktOsnova(Guid Kategoriya, Guid Marka);

/// <summary>
/// Пътят на един продукт през API-то: създаване, публикуване, кошче. Общ за
/// номера, изтриването и копието (Р177–Р180), защото и трите правят едно и също,
/// преди да стигнат до своя предмет.
/// </summary>
public static class ProduktPomoshtnitsi
{
    public const decimal Cena = 749.00m;

    /// <summary>Клиент, който праща токена на този служител с всяка заявка.</summary>
    public static async Task<HttpClient> KatoAsync(this PeroApiFactory fabrika, string imeyl)
    {
        var klient = await fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", sesiya.AccessToken);

        return klient;
    }

    public static async Task<ProduktOsnova> OsnovaAsync(this HttpClient klient, string prefiks)
    {
        var kategoriya = await klient.SazdayAsync<KategoriyaDetailTyalo>(
            "/api/categories",
            new { name = $"Категория {prefiks}", slug = $"{prefiks}-kategoriya" });
        var marka = await klient.SazdayAsync<MarkaDetailTyalo>(
            "/api/brands",
            new { name = $"Марка {prefiks}", slug = $"{prefiks}-marka" });

        return new ProduktOsnova(kategoriya.Id, marka.Id);
    }

    /// <summary>
    /// Пълно тяло: до публикуване липсва само снимката. `kratko` е за тестове,
    /// които правят много продукти: „Писалка“ в краткото описание влиза в
    /// търсенето и десетки такива продукти избутват чужда сцена от първата
    /// страница на резултатите.
    /// </summary>
    public static object TyaloNaProdukt(
        ProduktOsnova osnova,
        string ime,
        string? slug,
        string? sku = null,
        decimal? cena = Cena,
        int? nalichnost = 3,
        Guid? kopieOt = null,
        string? kratko = null) => new
        {
            name = ime,
            slug,
            kind = "Instrument",
            categoryId = osnova.Kategoriya,
            brandId = osnova.Marka,
            shortDescription = kratko ?? "Писалка със златно перо и лакиран корпус.",
            description = "<p>Описание, написано за този магазин.</p>",
            manufacturerName = "Newell Brands",
            manufacturerAddress = "Atlanta, GA, USA",
            euResponsibleName = "Newell Europe",
            euResponsibleAddress = "Hoofddorp, Nederland",
            sku,
            price = cena,
            stock = nalichnost,
            copyFromId = kopieOt,
        };

    public static Task<ProduktDetailTyalo> ProduktAsync(
        this HttpClient klient,
        ProduktOsnova osnova,
        string ime,
        string slug,
        string? sku = null) =>
        klient.SazdayAsync<ProduktDetailTyalo>(
            "/api/products", TyaloNaProdukt(osnova, ime, slug, sku));

    /// <summary>`POST`, който трябва да създаде нещо.</summary>
    public static async Task<T> SazdayAsync<T>(this HttpClient klient, string pat, object tyalo)
    {
        using var otgovor = await klient.PostAsJsonAsync(pat, tyalo);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<T>())!;
    }

    /// <summary>`PUT`, който трябва да мине.</summary>
    public static async Task<T> ZapishiAsync<T>(this HttpClient klient, string pat, object tyalo)
    {
        using var otgovor = await klient.PutAsJsonAsync(pat, tyalo);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<T>())!;
    }

    public static async Task<ProduktStranicaTyalo> TarsiProduktiAsync(
        this HttpClient klient,
        string zapitvane) =>
        (await klient.GetFromJsonAsync<ProduktStranicaTyalo>($"/api/products?{zapitvane}"))!;

    public static async Task<ProduktDetailTyalo> ProchetiProduktaAsync(
        this HttpClient klient,
        Guid id) =>
        (await klient.GetFromJsonAsync<ProduktDetailTyalo>($"/api/products/{id}"))!;

    public static async Task PremestiVKoshchetoAsync(this HttpClient klient, params Guid[] ida)
    {
        using var otgovor = await klient.PostAsJsonAsync("/api/products/trash", new { ids = ida });

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
    }

    /// <summary>
    /// Снимката влиза направо през базата: предметът е състоянието, не
    /// галерията. Публикуването минава през API-то, защото то слага
    /// `PublishedAt`.
    /// </summary>
    public static async Task PublikuvayAsync(
        this PeroApiFactory fabrika,
        HttpClient klient,
        Guid id)
    {
        await fabrika.VBazataAsync(async baza =>
        {
            baza.ProductImages.Add(new ProductImage
            {
                Id = Guid.CreateVersion7(),
                ProductId = id,
                MediaAssetId = Guid.CreateVersion7(),
                SortOrder = 0,
                Role = ProductImageRole.Main,
            });

            return await baza.SaveChangesAsync();
        });

        using var otgovor = await klient.PostAsync($"/api/products/{id}/publish", null);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
    }

    public static Task<Guid> VariantNaAsync(this PeroApiFactory fabrika, Guid produkt) =>
        fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(variant => variant.ProductId == produkt)
            .Select(variant => variant.Id)
            .SingleAsync());

    /// <summary>Единственият ред в дневника за това действие с този продукт.</summary>
    public static async Task<AuditRedTyalo> RedVDnevnikaAsync(
        this HttpClient admin,
        Guid produkt,
        string deystvie)
    {
        var stranica = await admin.GetFromJsonAsync<AuditStranicaTyalo>(
            $"/api/audit?entityType={Product.AuditType}&entityId={produkt}&action={deystvie}");

        return Assert.Single(stranica!.Items);
    }

    /// <summary>Надничане в базата, когато API-то не показва онова, което се проверява.</summary>
    public static Task<T> VBazataAsync<T>(
        this PeroApiFactory fabrika,
        Func<PeroDbContext, Task<T>> rabota) =>
        fabrika.SObhvatAsync(dostavchik =>
            rabota(dostavchik.GetRequiredService<PeroDbContext>()));
}
