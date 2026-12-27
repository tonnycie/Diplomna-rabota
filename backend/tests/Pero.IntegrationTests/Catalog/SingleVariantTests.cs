using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Stock;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Р211: магазинът засега е без избор на вариант. Изключените стоят в базата, но
/// нито магазинът, нито панелът ги показват или броят: продуктът се държи като
/// такъв с един артикул.
///
/// Сцената е `PalenProdukt`: два варианта по една ос, вторият изключен. Префиксът
/// е `ev`.
/// </summary>
[Collection(ApiCollection.Ime)]
public class SingleVariantTests
{
    private readonly PeroApiFactory _fabrika;

    public SingleVariantTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Magazinat_nyama_izbor_i_pokazva_edna_cena()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var palen = await PalenProdukt.SazdayAsync(klient, "ev1");

        await _fabrika.PublikuvayAsync(klient, palen.Id);

        // И със стара връзка към изключения: тя води до продукта, не до него.
        foreach (var vrazka in new[] { string.Empty, $"?variant={palen.Varianti[1].Sku}" })
        {
            var stranica = (await klient.GetFromJsonAsync<VitrinaProduktTyalo>(
                $"/api/catalog/product/ev1-palen{vrazka}"))!;

            Assert.False(stranica.HasVariantChoice);
            Assert.DoesNotContain("Variants", stranica.Sections);
            Assert.Single(Assert.Single(stranica.Axes).Values);
            Assert.Equal(palen.Varianti[0].Sku, stranica.Variant!.Sku);
            Assert.Equal((749.00m, 749.00m), (stranica.MinPrice!.Value, stranica.MaxPrice!.Value));
        }

        // Същото и в страницата, която сървърът рисува без JavaScript.
        var html = await klient.GetStringAsync("/produkt/ev1-palen");

        Assert.DoesNotContain("?variant=", html, StringComparison.Ordinal);
        Assert.DoesNotContain("AggregateOffer", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Panelat_i_skladat_broyat_samo_vklyucheniya()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var palen = await PalenProdukt.SazdayAsync(klient, "ev2");

        var red = Assert.Single((await klient.TarsiProduktiAsync("search=ev2-palen")).Items);

        Assert.Equal(
            (1, 1, palen.Varianti[0].Sku), (red.VariantCount, red.SkuCount, red.FirstSku));

        var detayl = (await klient.GetFromJsonAsync<JsonObject>($"/api/products/{palen.Id}"))!;

        Assert.Equal(palen.Varianti[0].Id, (Guid)detayl["inventory"]!["variantId"]!);
        Assert.Equal(1, (int)detayl["stockSummary"]!["variantCount"]!);
        Assert.Equal(4, (int)detayl["stockSummary"]!["forSale"]!);

        // Изключеният е на друга цена, но „цените се различават“ вече е невярно.
        Assert.False((bool)detayl["pricing"]!["priceVaries"]!);

        var sklad = (await klient.GetFromJsonAsync<StockPage>("/api/stock?q=EV2"))!;

        Assert.Equal([palen.Varianti[0].Id], sklad.Items
            .Where(edin => edin.ProductId == palen.Id)
            .Select(edin => edin.ProductVariantId));
    }

    /// <summary>
    /// „Инвентар“ пише само във включения. Номерът на изключения обаче остава
    /// зает: уникалният индекс не гледа кой е включен.
    /// </summary>
    [Fact]
    public async Task Inventar_se_zapisva_vav_vklyucheniya()
    {
        var scena = await SkladScena.VzemiAsync(_fabrika);
        var palen = await PalenProdukt.SazdayAsync(scena.Admin, "ev3");
        var (vklyuchen, izklyuchen) = (palen.Varianti[0], palen.Varianti[1]);
        var produkt = new SkladProdukt(palen.Id, vklyuchen.Id, "ev3-palen", vklyuchen.Sku!);

        using (var zapis = await InventorySaveTests.ZapishiAsync(scena, produkt, inventar =>
            (inventar["onShelf"], inventar["seenOnShelf"], inventar["reason"], inventar["mpn"]) =
                (9, 4, "Преброено", "1904823")))
        {
            Assert.True(zapis.IsSuccessStatusCode, await zapis.Content.ReadAsStringAsync());
        }

        Assert.Equal(9, await scena.StockAsync(vklyuchen.Id));
        Assert.Equal(4, await scena.StockAsync(izklyuchen.Id));
        Assert.Equal(["Initial +4"], await scena.KnigataAsync(izklyuchen.Id));

        using var zaet = await InventorySaveTests.ZapishiAsync(
            scena, produkt, inventar => inventar["sku"] = izklyuchen.Sku);

        Assert.Equal(HttpStatusCode.Conflict, zaet.StatusCode);
        Assert.Equal("product.sku_taken", (await zaet.ProblemAsync())!.Code);
    }

    /// <summary>
    /// Копието е с един вариант, затова номерът, цената и наличността са тези от
    /// формата (Р180), а не на оригинала.
    /// </summary>
    [Fact]
    public async Task Kopieto_e_s_edin_variant_i_s_cenata_ot_zayavkata()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var palen = await PalenProdukt.SazdayAsync(klient, "ev4");

        var kopie = await klient.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(
                palen.Osnova, "Копие ev4", "ev4-kopie",
                sku: "EV4-NOV", cena: 700.00m, nalichnost: 11, kopieOt: palen.Id));

        var variant = Assert.Single((await klient.GetFromJsonAsync<VariantTyalo[]>(
            $"/api/products/{kopie.Id}/variants"))!);

        Assert.Equal(("EV4-NOV", 700.00m, 11, true),
            (variant.Sku, variant.Price, variant.Stock, variant.IsActive));
    }

    /// <summary>
    /// Продукт, на който всичко е изключено, пак се вижда в „Склад“: иначе няма
    /// откъде да се поправи.
    /// </summary>
    [Fact]
    public async Task Bez_nito_edin_vklyuchen_se_vizhdat_vsichki()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var palen = await PalenProdukt.SazdayAsync(klient, "ev5");

        await _fabrika.VBazataAsync(baza => baza.ProductVariants
            .Where(variant => variant.ProductId == palen.Id)
            .ExecuteUpdateAsync(red => red.SetProperty(variant => variant.IsActive, false)));

        var sklad = (await klient.GetFromJsonAsync<StockPage>("/api/stock?q=EV5"))!;

        Assert.Equal(2, sklad.Items.Count(edin => edin.ProductId == palen.Id));
    }
}
