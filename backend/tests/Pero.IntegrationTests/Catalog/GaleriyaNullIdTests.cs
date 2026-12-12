using System.Net;
using System.Net.Http.Json;
using System.Text;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Тялото, което праща `tools/proverka-etap-05.ps1`: два реда с ИЗРИЧНО
/// `"id": null` и `"altText": null`, а не с липсващи полета. Проверката на
/// Етап 5 отчете 200 с ЕДИН ред — този тест казва дали договорът се държи
/// другояче при изрична нула, или скриптът чете отговора погрешно.
/// </summary>
[Collection(ApiCollection.Ime)]
public class GaleriyaNullIdTests
{
    private readonly PeroApiFactory _fabrika;

    public GaleriyaNullIdTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Galeriyata_priema_dva_reda_s_izrichno_null_id()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);
        var token = sesiya.AccessToken;

        var kategoriya = await SazdayAsync<KategoriyaDetailTyalo>(
            klient, token, "/api/categories",
            new { name = "Категория pn1", slug = "pn1-kategoriya" });

        var marka = await SazdayAsync<MarkaDetailTyalo>(
            klient, token, "/api/brands",
            new { name = "Марка pn1", slug = "pn1-marka" });

        var produkt = await SazdayAsync<ProduktDetailTyalo>(
            klient, token, "/api/products",
            new
            {
                name = "Продукт pn1",
                slug = "pn1-produkt",
                kind = "Instrument",
                categoryId = kategoriya.Id,
                brandId = marka.Id,
            });

        var parva = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 900, 600);
        var vtora = await TestoviPomoshtnitsi.KachiSnimkaAsync(klient, token, 800, 600);

        // Низът е сглобен на ръка, за да е БУКВА ПО БУКВА същият като онзи,
        // който PowerShell праща: `ConvertTo-Json` изписва нулите изрично.
        var telo = "{\"images\":["
            + "{\"altText\":null,\"id\":null,\"mediaAssetId\":\"" + parva.Media.Id + "\",\"role\":\"Main\"},"
            + "{\"altText\":null,\"id\":null,\"mediaAssetId\":\"" + vtora.Media.Id + "\",\"role\":\"Scale\"}"
            + "]}";

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Put, $"/api/products/{produkt.Id}/images", accessToken: token);

        zayavka.Content = new StringContent(telo, Encoding.UTF8, "application/json");

        using var otgovor = await klient.SendAsync(zayavka);

        var izhod = await otgovor.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var galeriya = await otgovor.Content.ReadFromJsonAsync<SnimkaTyalo[]>()
            ?? throw new InvalidOperationException("Галерията не върна тяло.");

        Assert.Equal(2, galeriya.Length);
        Assert.Equal([0, 1], galeriya.Select(snimka => snimka.SortOrder));
        Assert.Equal(parva.Media.Id, galeriya[0].MediaAssetId);
        Assert.Equal("Main", galeriya[0].Role);
        Assert.Equal("Scale", galeriya[1].Role);

        // Ако паднем на горните, изходът влиза в съобщението: инак не се
        // вижда какво е върнал сървърът.
        Assert.False(izhod.Length == 0, izhod);
    }

    private static async Task<T> SazdayAsync<T>(
        HttpClient klient,
        string token,
        string pat,
        object telo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(HttpMethod.Post, pat, telo, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<T>()
            ?? throw new InvalidOperationException($"{pat} не върна тяло.");
    }
}
