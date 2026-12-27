using System.Net;
using System.Net.Http.Json;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Алтернативният текст от библиотеката в магазина (Р191).
///
/// Продуктът обещаваше „празно значи вземи го от библиотеката“, но никой не го
/// правеше: текстът, написан във „Файлове“, не стигаше до клиента. Питат се
/// всички места, където се показва снимка на продукт.
///
/// Префиксът е `ab`.
/// </summary>
[Collection(ApiCollection.Ime)]
public class LibraryAltTextTests
{
    private readonly PeroApiFactory _fabrika;

    public LibraryAltTextTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Bez_svoy_tekst_se_pokazva_tozi_ot_bibliotekata()
    {
        var (klient, kupuvach, snimka) = await ScenaAsync("ab1", svoy: null);

        await OpishiAsync(klient, snimka, "Черна писалка ab1, първи текст");
        await NavsyakadeAsync(kupuvach, "ab1", "Черна писалка ab1, първи текст");

        // Промяната в библиотеката се вижда, без да се пипа продуктът.
        await OpishiAsync(klient, snimka, "Черна писалка ab1, втори текст");
        await NavsyakadeAsync(kupuvach, "ab1", "Черна писалка ab1, втори текст");
    }

    [Fact]
    public async Task Svoyat_tekst_na_produkta_e_s_predimstvo()
    {
        var (klient, kupuvach, snimka) = await ScenaAsync("ab2", svoy: "Своят текст ab2");

        await OpishiAsync(klient, snimka, "Текстът от библиотеката ab2");

        await NavsyakadeAsync(kupuvach, "ab2", "Своят текст ab2");
    }

    /// <summary>
    /// Без текст и на двете места остава сегашното: сървърният HTML пада на
    /// името, а количката мълчи, защото името е до снимката.
    /// </summary>
    [Fact]
    public async Task Bez_nito_edin_tekst_ostava_kakto_e_bilo()
    {
        var (_, kupuvach, _) = await ScenaAsync("ab3", svoy: null);

        var (stranica, html, karta, red) = await ProchetiAsync(kupuvach, "ab3");

        Assert.Equal(string.Empty, Assert.Single(stranica.Gallery).Alt);
        Assert.Contains("alt=\"Писалка ab3\"", html);
        Assert.Null(karta.ImageAlt);
        Assert.Null(red.ImageAlt);
    }

    // --- Помощници -------------------------------------------------------------

    private static async Task NavsyakadeAsync(HttpClient kupuvach, string prefiks, string tekst)
    {
        var (stranica, html, karta, red) = await ProchetiAsync(kupuvach, prefiks);

        Assert.Equal(tekst, Assert.Single(stranica.Gallery).Alt);
        Assert.Contains($"alt=\"{tekst}\"", html);
        Assert.Equal(tekst, karta.ImageAlt);
        Assert.Equal(tekst, red.ImageAlt);
    }

    private static async Task<(VitrinaProduktTyalo, string, KatalogKartaTyalo, KolichkaRedTyalo)>
        ProchetiAsync(HttpClient kupuvach, string prefiks)
    {
        var stranica = await kupuvach.GetFromJsonAsync<VitrinaProduktTyalo>(
            $"/api/catalog/product/{prefiks}-pisalka");
        var html = await kupuvach.GetStringAsync($"/produkt/{prefiks}-pisalka");
        var katalog = await kupuvach.GetFromJsonAsync<KatalogStranicaTyalo>(
            $"/api/catalog/category/{prefiks}-kategoriya");
        var kolichka = await kupuvach.GetFromJsonAsync<KolichkaTyalo>("/api/cart");

        return (
            stranica!,
            html,
            Assert.Single(katalog!.Items),
            Assert.Single(kolichka!.Items));
    }

    /// <summary>Публикуван продукт с една снимка, вече и в количката на купувача.</summary>
    private async Task<(HttpClient Klient, HttpClient Kupuvach, Guid Snimka)> ScenaAsync(
        string prefiks,
        string? svoy)
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);
        var osnova = await klient.OsnovaAsync(prefiks);
        var produkt = await klient.ProduktAsync(
            osnova, $"Писалка {prefiks}", $"{prefiks}-pisalka", $"{prefiks.ToUpperInvariant()}-0001");

        var snimka = (await TestoviPomoshtnitsi.KachiSnimkaAsync(
            klient, klient.DefaultRequestHeaders.Authorization!.Parameter!, 900, 600)).Media.Id;

        using var galeriya = await klient.PutAsJsonAsync($"/api/products/{produkt.Id}/images", new
        {
            images = new[] { new { mediaAssetId = snimka, role = "Main", altText = svoy } },
        });

        Assert.Equal(HttpStatusCode.OK, galeriya.StatusCode);

        using var publikuvan = await klient.PostAsync($"/api/products/{produkt.Id}/publish", null);

        Assert.Equal(HttpStatusCode.OK, publikuvan.StatusCode);

        var kupuvach = await _fabrika.KlientSBiskvitkiAsync();

        using var dobaven = await kupuvach.PostAsJsonAsync("/api/cart/items", new
        {
            productVariantId = await _fabrika.VariantNaAsync(produkt.Id), quantity = 1,
        });

        dobaven.EnsureSuccessStatusCode();

        return (klient, kupuvach, snimka);
    }

    private static Task OpishiAsync(HttpClient klient, Guid snimka, string tekst) =>
        klient.ZapishiAsync<MediaDetailTyalo>($"/api/media/{snimka}", new
        {
            altText = tekst,
            title = (string?)null,
            shortDescription = (string?)null,
            longDescription = (string?)null,
        });

    private sealed record KolichkaTyalo(KolichkaRedTyalo[] Items);

    private sealed record KolichkaRedTyalo(string? ImageAlt);
}
