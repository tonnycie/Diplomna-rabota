using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// PDF влезе в библиотеката (Р183), а снимката на марка, категория, серия, таг,
/// стойност и продукт се проверяваше само за съществуване. Без отказа тук
/// магазинът би показал счупена картинка на мястото на логото.
///
/// Всяко място се пита и със снимка: отказ, който идва от друга грешка в
/// тялото, би изглеждал като успех на проверката.
/// </summary>
[Collection(ApiCollection.Ime)]
public class DokumentKatoSnimkaTests
{
    private readonly PeroApiFactory _fabrika;

    public DokumentKatoSnimkaTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Pdf_ne_moze_da_stane_snimka_v_kataloga()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        var pdf = await KachiPdfAsync(klient);
        var snimka = await KachiSnimkaAsync(klient);

        var osnova = await klient.OsnovaAsync("dks");
        var atribut = await klient.SazdayAsync<AtributDetailTyalo>("/api/attributes", new
        {
            name = "Покритие dks",
            slug = "dks-pokritie",
            inputKind = "Swatch",
            isFilterable = true,
            helpText = "Мостра.",
        });

        await SamoSnimkaAsync(klient, "/api/brands", (id, sufiks) => new
        {
            name = $"Марка {sufiks}", slug = $"dks-marka-{sufiks}", logoMediaAssetId = id,
        }, pdf, snimka);

        await SamoSnimkaAsync(klient, "/api/categories", (id, sufiks) => new
        {
            name = $"Категория {sufiks}", slug = $"dks-kategoriya-{sufiks}", imageMediaAssetId = id,
        }, pdf, snimka);

        await SamoSnimkaAsync(klient, $"/api/brands/{osnova.Marka}/series", (id, sufiks) => new
        {
            name = $"Серия {sufiks}", slug = $"dks-seriya-{sufiks}", imageMediaAssetId = id,
        }, pdf, snimka);

        await SamoSnimkaAsync(klient, "/api/tags", (id, sufiks) => new
        {
            kind = "Occasion", name = $"Таг {sufiks}", slug = $"dks-tag-{sufiks}", imageMediaAssetId = id,
        }, pdf, snimka);

        await SamoSnimkaAsync(klient, $"/api/attributes/{atribut.Id}/values", (id, sufiks) => new
        {
            name = $"Мостра {sufiks}", slug = $"dks-mostra-{sufiks}", swatchMediaAssetId = id,
        }, pdf, snimka);
    }

    [Fact]
    public async Task Pdf_ne_vliza_v_galeriyata_na_produkt()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.UpravitelImeyl);

        var pdf = await KachiPdfAsync(klient);
        var snimka = await KachiSnimkaAsync(klient);

        var osnova = await klient.OsnovaAsync("dkg");
        var produkt = await klient.ProduktAsync(osnova, "Писалка dkg", "dkg-pisalka");
        var adres = $"/api/products/{produkt.Id}/images";

        // И когато до него има истинска снимка: една грешна спира цялата галерия.
        using var otkaz = await klient.PutAsJsonAsync(adres, new
        {
            images = new[] { new { mediaAssetId = snimka }, new { mediaAssetId = pdf } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, otkaz.StatusCode);
        Assert.Equal("media.not_found", (await otkaz.ProblemAsync())?.Code);

        using var priet = await klient.PutAsJsonAsync(adres, new
        {
            images = new[] { new { mediaAssetId = snimka } },
        });

        Assert.Equal(HttpStatusCode.OK, priet.StatusCode);
    }

    private static async Task SamoSnimkaAsync(
        HttpClient klient,
        string adres,
        Func<Guid, string, object> tyalo,
        Guid pdf,
        Guid snimka)
    {
        using var otkaz = await klient.PostAsJsonAsync(adres, tyalo(pdf, "s-pdf"));

        Assert.True(
            otkaz.StatusCode == HttpStatusCode.BadRequest,
            $"{adres} прие PDF за снимка: {(int)otkaz.StatusCode}.");
        Assert.Equal("media.not_found", (await otkaz.ProblemAsync())?.Code);

        using var priet = await klient.PostAsJsonAsync(adres, tyalo(snimka, "sas-snimka"));

        Assert.True(
            priet.StatusCode == HttpStatusCode.Created,
            $"{adres} отказа и истинска снимка: {(int)priet.StatusCode}.");
    }

    private static async Task<Guid> KachiSnimkaAsync(HttpClient klient) =>
        (await TestoviPomoshtnitsi.KachiSnimkaAsync(
            klient, klient.DefaultRequestHeaders.Authorization!.Parameter!, 300, 200)).Media.Id;

    private static async Task<Guid> KachiPdfAsync(HttpClient klient)
    {
        var fayl = new ByteArrayContent(
            Encoding.ASCII.GetBytes($"%PDF-1.4\n% {Guid.NewGuid()}\n%%EOF\n"));
        fayl.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");

        using var forma = new MultipartFormDataContent { { fayl, "file", "garantsiya.pdf" } };
        using var otgovor = await klient.PostAsync("/api/media", forma);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<KachenoTyalo>())!.Media.Id;
    }
}
