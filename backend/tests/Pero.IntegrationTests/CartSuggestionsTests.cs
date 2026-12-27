using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Carts;
using Pero.Domain.Catalog;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// „Допълни поръчката“ (Р213): `GET /api/cart/suggestions`. Допълващите на
/// продуктите в количката, по реда на редовете ѝ; без тях, съвместимите им
/// консумативи.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CartSuggestionsTests
{
    private const string Pat = "/api/cart/suggestions";

    private readonly PeroApiFactory _fabrika;

    public CartSuggestionsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Dopalvashtite_idvat_po_reda_na_redovete_v_kolichkata()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var (parvi, vtori) = (await scena.ProduktAsync(5), await scena.ProduktAsync(5));
        var (a, b, c) = (
            await scena.ProduktAsync(5), await scena.ProduktAsync(5), await scena.ProduktAsync(5));

        await DopalvashtiAsync(scena, parvi, c, a);
        await DopalvashtiAsync(scena, vtori, a, b);

        // „А“ го предлагат и двата: остава на първото си място.
        var kupuvach = await scena.KupuvachAsync((parvi.Variant, 1), (vtori.Variant, 1));

        Assert.Equal([c.Slug, a.Slug, b.Slug], await PredlozheniAsync(kupuvach));

        var obratno = await scena.KupuvachAsync((vtori.Variant, 1), (parvi.Variant, 1));

        Assert.Equal([a.Slug, b.Slug, c.Slug], await PredlozheniAsync(obratno));
    }

    /// <summary>
    /// Резервата е по продукт, не за цялата количка: единият е с допълващи, другият
    /// дава консумативите си (И8).
    /// </summary>
    [Fact]
    public async Task Bez_dopalvashti_se_predlagat_konsumativite()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var (sas, bez) = (await scena.ProduktAsync(5), await scena.ProduktAsync(5));
        var (kalaf, mastilo, palnitel, chuzhd) = (
            await scena.ProduktAsync(5), await scena.ProduktAsync(5),
            await scena.ProduktAsync(5), await scena.ProduktAsync(5));

        await DopalvashtiAsync(scena, sas, kalaf);
        await SavmestimostAsync(scena, sas, [], [chuzhd]);

        // „Пасва на“ е обратната посока и не е предложение: купувачът на пълнителя вече
        // има писалка.
        await SavmestimostAsync(scena, bez, [chuzhd], [palnitel, mastilo]);

        var kupuvach = await scena.KupuvachAsync((bez.Variant, 1), (sas.Variant, 1));

        Assert.Equal(
            [palnitel.Slug, mastilo.Slug, kalaf.Slug], await PredlozheniAsync(kupuvach));
    }

    [Fact]
    public async Task Kakvoto_e_v_kolichkata_ne_se_predlaga()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var moyat = await scena.ProduktAsync(5);
        var (a, b) = (await scena.ProduktAsync(5), await scena.ProduktAsync(5));

        await DopalvashtiAsync(scena, moyat, a, b);
        await DopalvashtiAsync(scena, a, moyat);

        var kupuvach = await scena.KupuvachAsync((moyat.Variant, 1));

        Assert.Equal([a.Slug, b.Slug], await PredlozheniAsync(kupuvach));

        using var dobavyane = await kupuvach.PostAsJsonAsync(
            "/api/cart/items", new { productVariantId = a.Variant, quantity = 1 });

        dobavyane.EnsureSuccessStatusCode();

        Assert.Equal([b.Slug], await PredlozheniAsync(kupuvach));
    }

    /// <summary>
    /// Скритият и черновата не се предлагат. Избраното на ръка обаче остава избрано:
    /// докато има допълващи, консумативите не идват на мястото им.
    /// </summary>
    [Fact]
    public async Task Skritiyat_ne_se_predlaga()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var moyat = await scena.ProduktAsync(5);
        var (a, b, konsumativ) = (
            await scena.ProduktAsync(5), await scena.ProduktAsync(5), await scena.ProduktAsync(5));

        await DopalvashtiAsync(scena, moyat, a, b);
        await SavmestimostAsync(scena, moyat, [], [konsumativ]);

        var kupuvach = await scena.KupuvachAsync((moyat.Variant, 1));

        await SkriyAsync(scena, a);

        Assert.Equal([b.Slug], await PredlozheniAsync(kupuvach));

        await SkriyAsync(scena, b);

        Assert.Empty(await PredlozheniAsync(kupuvach));
    }

    [Fact]
    public async Task Predlagat_se_nay_mnogo_osem()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var moyat = await scena.ProduktAsync(5);
        var drugi = new List<SkladProdukt>();

        for (var nomer = 0; nomer < CatalogLimits.PredlozheniyaVKolichkata + 2; nomer++)
        {
            drugi.Add(await scena.ProduktAsync(5));
        }

        await DopalvashtiAsync(scena, moyat, [.. drugi]);

        // Скритият не заема място от осемте.
        await SkriyAsync(scena, drugi[0]);

        var kupuvach = await scena.KupuvachAsync((moyat.Variant, 1));

        Assert.Equal(
            drugi.Skip(1).Take(8).Select(red => red.Slug), await PredlozheniAsync(kupuvach));
    }

    /// <summary>
    /// Празната количка дава празен списък. Четенето не слага бисквитка и не ражда
    /// запис, по същата причина като `GET /api/cart`.
    /// </summary>
    [Fact]
    public async Task Praznata_dava_prazen_spisak_bez_biskvitka_i_bez_zapis()
    {
        var klient = await _fabrika.KlientSBiskvitkiAsync();
        var predi = await _fabrika.VBazataAsync(baza => baza.Carts.CountAsync());

        using var otgovor = await klient.GetAsync(Pat);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Equal("[]", await otgovor.Content.ReadAsStringAsync());
        Assert.DoesNotContain(
            otgovor.Headers.TryGetValues("Set-Cookie", out var redove) ? redove : [],
            red => red.Contains(CartLimits.ImeNaBiskvitka, StringComparison.Ordinal));
        Assert.Equal(predi, await _fabrika.VBazataAsync(baza => baza.Carts.CountAsync()));
    }

    // --- Помощници ----------------------------------------------------------

    private static async Task<string[]> PredlozheniAsync(HttpClient kupuvach) =>
        [.. (await kupuvach.GetFromJsonAsync<KatalogKartaTyalo[]>(Pat))!.Select(karta => karta.Slug)];

    private static Task DopalvashtiAsync(
        SkladScena scena, SkladProdukt produkt, params SkladProdukt[] drugi) =>
        scena.Admin.ZapishiAsync<VrazkiTyalo>(
            $"/api/products/{produkt.Id}/links",
            new { upsells = Array.Empty<Guid>(), complements = drugi.Select(red => red.Id) });

    private static Task SavmestimostAsync(
        SkladScena scena, SkladProdukt produkt, SkladProdukt[] pasvaNa, SkladProdukt[] konsumativi) =>
        scena.Admin.ZapishiAsync<SavmestimostTyalo>(
            $"/api/products/{produkt.Id}/compatibility",
            new
            {
                fitsOn = pasvaNa.Select(red => red.Id),
                consumables = konsumativi.Select(red => red.Id),
            });

    private static async Task SkriyAsync(SkladScena scena, SkladProdukt produkt)
    {
        using var otgovor = await scena.Admin.PostAsync($"/api/products/{produkt.Id}/unpublish", null);

        otgovor.EnsureSuccessStatusCode();
    }
}
