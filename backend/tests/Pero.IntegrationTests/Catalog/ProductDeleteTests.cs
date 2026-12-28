using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Stock;
using Pero.Domain.Catalog;
using Pero.Domain.Orders;
using Pero.Domain.Stock;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Окончателното изтриване и „Изчерпани“ (Р178).
///
/// Предметът е един въпрос: има ли продуктът история. Без нея изчезва цял; с
/// нея остава, иначе старите числа в склада и в поръчките нямат обяснение.
///
/// Префиксът е `iz`.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductDeleteTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductDeleteTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Кога се отказва ----------------------------------------------------

    /// <summary>
    /// Проверката е на сървъра: колега може да е върнал продукта, докато моят
    /// екран още го показва в кошчето.
    /// </summary>
    [Fact]
    public async Task Izvan_koshcheto_ne_se_trie()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("iz1");
        var chernova = await klient.ProduktAsync(osnova, "Чернова iz1", "iz1-chernova");
        var publikuvan = await klient.ProduktAsync(
            osnova, "Публикуван iz1", "iz1-publikuvan", "IZ1-0001");
        var skrit = await klient.ProduktAsync(osnova, "Скрит iz1", "iz1-skrit");

        await _fabrika.PublikuvayAsync(klient, publikuvan.Id);

        using var skrivane = await klient.PostAsync($"/api/products/{skrit.Id}/unpublish", null);

        skrivane.EnsureSuccessStatusCode();

        await OtkazvaAsync(klient, chernova.Id, "Draft");
        await OtkazvaAsync(klient, publikuvan.Id, "Published");
        await OtkazvaAsync(klient, skrit.Id, "Hidden");
    }

    [Fact]
    public async Task Nepoznat_dava_404()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await klient.DeleteAsync($"/api/products/{Guid.CreateVersion7()}");

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
        Assert.Equal("product.not_found", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Redaktorat_i_neznayniyat_ne_triyat()
    {
        var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);
        var neznaen = await _fabrika.KlientAsync();
        var pat = $"/api/products/{Guid.CreateVersion7()}";

        using var otRedaktora = await redaktor.DeleteAsync(pat);
        using var bezVhod = await neznaen.DeleteAsync(pat);

        Assert.Equal(HttpStatusCode.Forbidden, otRedaktora.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, bezVhod.StatusCode);
    }

    // --- Без история: изчезва -----------------------------------------------

    [Fact]
    public async Task Bez_istoriya_iztrivaneto_otnasya_vsichko_negovo()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var palen = await PalenProdukt.SazdayAsync(klient, "iz2");
        var varianti = palen.Varianti.Select(variant => variant.Id).ToArray();
        var kupuvach = await _fabrika.KlientSBiskvitkiAsync();

        // Номерата вече са по вариантите, липсва само публикуването.
        using var publikuvane = await klient.PostAsync($"/api/products/{palen.Id}/publish", null);

        publikuvane.EnsureSuccessStatusCode();

        using var dobavyane = await kupuvach.PostAsJsonAsync(
            "/api/cart/items", new { productVariantId = varianti[0], quantity = 1 });

        dobavyane.EnsureSuccessStatusCode();

        await klient.PremestiVKoshchetoAsync(palen.Id);

        Assert.True(await IztriyAsync(klient, palen.Id));

        using var sled = await klient.GetAsync($"/api/products/{palen.Id}");

        Assert.Equal(HttpStatusCode.NotFound, sled.StatusCode);

        var ostanali = await _fabrika.VBazataAsync(async baza =>
            await baza.ProductVariants.CountAsync(red => red.ProductId == palen.Id)
            + await baza.ProductVariantValues.CountAsync(
                red => varianti.Contains(red.ProductVariantId))
            + await baza.ProductPriceHistory.CountAsync(
                red => varianti.Contains(red.ProductVariantId))
            + await baza.ProductImages.CountAsync(red => red.ProductId == palen.Id)
            + await baza.ProductAttributeValues.CountAsync(red => red.ProductId == palen.Id)
            + await baza.ProductCompatibility.CountAsync(red =>
                red.ProductId == palen.Id || red.CompatibleWithProductId == palen.Id)
            + await baza.CartItems.CountAsync(red => varianti.Contains(red.ProductVariantId)));

        Assert.Equal(0, ostanali);

        // Другата страна на съвместимостта е цяла, а файлът е в библиотеката.
        var drug = palen.Savmestimost.FitsOn[0];

        Assert.Equal(drug.Name, (await klient.ProchetiProduktaAsync(drug.Id)).Name);

        using var snimka = await klient.GetAsync(
            $"/api/media/{palen.Galeriya[0].MediaAssetId}");

        Assert.Equal(HttpStatusCode.OK, snimka.StatusCode);
    }

    // --- С история: „Изчерпани“ ---------------------------------------------

    [Fact]
    public async Task S_dvizhenie_v_sklada_stava_izcherpan()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("iz3");
        var produkt = await klient.ProduktAsync(osnova, "Преброен iz3", "iz3-prebroen", "IZ3-0001");
        var variant = await _fabrika.VariantNaAsync(produkt.Id);

        await KorigirayAsync(klient, variant);
        await klient.PremestiVKoshchetoAsync(produkt.Id);

        var predi = await DvizheniyaAsync(variant);

        Assert.False(await IztriyAsync(klient, produkt.Id));
        Assert.Equal("Discontinued", (await klient.ProchetiProduktaAsync(produkt.Id)).Status);
        Assert.Equal(1, predi);
        Assert.Equal(predi, await DvizheniyaAsync(variant));
    }

    /// <summary>
    /// Поръчки отпреди движенията в склада (M0015) нямат ред в книгата, затова
    /// се питат и те. Редът може да сочи продукта, варианта или и двете.
    /// </summary>
    [Theory]
    [InlineData("iz4a", true, false)]
    [InlineData("iz4b", false, true)]
    public async Task Porachvan_bez_dvizhenie_sashto_stava_izcherpan(
        string prefiks,
        bool poProdukt,
        bool poVariant)
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync(prefiks);
        var produkt = await klient.ProduktAsync(osnova, $"Поръчван {prefiks}", $"{prefiks}-produkt");
        var variant = await _fabrika.VariantNaAsync(produkt.Id);

        await PorachkaAsync(poProdukt ? produkt.Id : null, poVariant ? variant : null);
        await klient.PremestiVKoshchetoAsync(produkt.Id);

        Assert.Equal(0, await DvizheniyaAsync(variant));
        Assert.False(await IztriyAsync(klient, produkt.Id));
        Assert.Equal("Discontinued", (await klient.ProchetiProduktaAsync(produkt.Id)).Status);
    }

    // --- Къде се вижда изчерпаният ------------------------------------------

    [Fact]
    public async Task Izcherpaniyat_e_v_spisaka_no_ne_i_v_sklada()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("iz5");
        var produkt = await klient.ProduktAsync(osnova, "Свършил iz5", "iz5-svarshil", "IZ5-0001");
        var variant = await _fabrika.VariantNaAsync(produkt.Id);

        await klient.ZapishiAsync<VariantTyalo>($"/api/variants/{variant}", new
        {
            sku = "IZ5-0001",
            price = ProduktPomoshtnitsi.Cena,
            stock = 3,
            lowStockThreshold = 5,
            isActive = true,
        });

        // Преди това редът е и на двете места: иначе тестът би минал и при
        // празен склад.
        Assert.Single((await SkladAsync(klient, "iz5")).Items);
        Assert.Contains(await NiskaNalichnostAsync(klient), red => red.Sku == "IZ5-0001");

        await IzcherpiAsync(klient, produkt.Id, novaNalichnost: 2);

        Assert.Equal(
            "Discontinued", Assert.Single((await klient.TarsiProduktiAsync("search=iz5")).Items).Status);
        Assert.Single((await klient.TarsiProduktiAsync("search=iz5&status=Discontinued")).Items);
        Assert.Empty((await klient.TarsiProduktiAsync("search=iz5&status=Trashed")).Items);

        Assert.Empty((await SkladAsync(klient, "iz5")).Items);
        Assert.DoesNotContain(await NiskaNalichnostAsync(klient), red => red.Sku == "IZ5-0001");
    }

    [Fact]
    public async Task Izcherpaniyat_go_nyama_v_magazina_i_v_kolichkata_e_nedostapen()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("iz6");
        var produkt = await klient.ProduktAsync(osnova, "Купуван iz6", "iz6-kupuvan", "IZ6-0001");
        var kupuvach = await _fabrika.KlientSBiskvitkiAsync();
        var red = new { productVariantId = await _fabrika.VariantNaAsync(produkt.Id), quantity = 1 };

        await _fabrika.PublikuvayAsync(klient, produkt.Id);

        Assert.Contains("iz6-kupuvan", await kupuvach.GetStringAsync("/api/catalog/category/iz6-kategoriya"));
        Assert.Contains("iz6-kupuvan", await kupuvach.GetStringAsync("/api/catalog/search?q=iz6"));
        Assert.Contains("iz6-kupuvan", await kupuvach.GetStringAsync("/sitemap-produkti.xml"));

        using var predi = await kupuvach.PostAsJsonAsync("/api/cart/items", red);

        predi.EnsureSuccessStatusCode();

        await IzcherpiAsync(klient, produkt.Id);

        Assert.DoesNotContain(
            "iz6-kupuvan", await kupuvach.GetStringAsync("/api/catalog/category/iz6-kategoriya"));
        Assert.DoesNotContain(
            "iz6-kupuvan", await kupuvach.GetStringAsync("/api/catalog/search?q=iz6"));
        Assert.DoesNotContain("iz6-kupuvan", await kupuvach.GetStringAsync("/sitemap-produkti.xml"));

        var kolichka = await kupuvach.GetFromJsonAsync<KolichkaTyalo>("/api/cart");

        Assert.False(Assert.Single(kolichka!.Items).Available);

        using var otnovo = await kupuvach.PostAsJsonAsync("/api/cart/items", red);

        Assert.Equal(HttpStatusCode.NotFound, otnovo.StatusCode);
    }

    /// <summary>
    /// Като в кошчето: 410 само ако адресът е бил в индекса. Без изричната
    /// проверка никога непубликуван изчерпан се отваря в магазина като чернова.
    /// </summary>
    [Fact]
    public async Task Adresat_na_izcherpaniya_e_410_ili_404()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("iz7");
        var publikuvan = await klient.ProduktAsync(osnova, "Бил iz7", "iz7-bil", "IZ7-0001");
        var chernova = await klient.ProduktAsync(osnova, "Не е бил iz7", "iz7-ne-e-bil", "IZ7-0002");

        await _fabrika.PublikuvayAsync(klient, publikuvan.Id);
        await IzcherpiAsync(klient, publikuvan.Id);
        await IzcherpiAsync(klient, chernova.Id);

        var posetitel = await _fabrika.KlientAsync();

        using var bil = await posetitel.GetAsync("/api/catalog/product/iz7-bil");
        using var neEBil = await posetitel.GetAsync("/api/catalog/product/iz7-ne-e-bil");
        using var stranica = await posetitel.GetAsync("/produkt/iz7-ne-e-bil");

        Assert.Equal(HttpStatusCode.Gone, bil.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, neEBil.StatusCode);
        Assert.Equal("catalog.product_not_found", (await neEBil.ProblemAsync())?.Code);
        Assert.Equal(HttpStatusCode.NotFound, stranica.StatusCode);
    }

    // --- Накъде може да излезе ----------------------------------------------

    [Fact]
    public async Task Izcherpaniyat_se_publikuva_otnovo_no_ne_se_vrashta_ot_koshcheto()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("iz8");
        var produkt = await klient.ProduktAsync(osnova, "Пак в продажба iz8", "iz8-pak", "IZ8-0001");

        await _fabrika.PublikuvayAsync(klient, produkt.Id);
        await IzcherpiAsync(klient, produkt.Id);

        using var vrashtane = await klient.PostAsync($"/api/products/{produkt.Id}/restore", null);

        Assert.Equal(HttpStatusCode.Conflict, vrashtane.StatusCode);
        Assert.Equal("product.not_trashed", (await vrashtane.ProblemAsync())?.Code);

        // Да го изтриеш втори път също минава през кошчето.
        await OtkazvaAsync(klient, produkt.Id, "Discontinued");

        using var publikuvane = await klient.PostAsync($"/api/products/{produkt.Id}/publish", null);

        Assert.Equal(HttpStatusCode.OK, publikuvane.StatusCode);
        Assert.Equal("Published", (await klient.ProchetiProduktaAsync(produkt.Id)).Status);
    }

    /// <summary>Проверката за пълнота (Р42) остава и за изчерпания.</summary>
    [Fact]
    public async Task Nepalen_izcherpan_ne_se_publikuva()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("iz9");
        var produkt = await klient.ProduktAsync(osnova, "Без снимка iz9", "iz9-bez", "IZ9-0001");

        await IzcherpiAsync(klient, produkt.Id);

        using var publikuvane = await klient.PostAsync($"/api/products/{produkt.Id}/publish", null);

        Assert.Equal(HttpStatusCode.BadRequest, publikuvane.StatusCode);
        Assert.Equal("product.incomplete", (await publikuvane.ProblemAsync())?.Code);
        Assert.Equal("Discontinued", (await klient.ProchetiProduktaAsync(produkt.Id)).Status);
    }

    // --- Помощници ----------------------------------------------------------

    private sealed record IztritTyalo(bool Deleted);

    private sealed record KolichkaTyalo(KolichkaRedTyalo[] Items);

    private sealed record KolichkaRedTyalo(bool Available);

    private static async Task<bool> IztriyAsync(HttpClient klient, Guid produkt)
    {
        using var otgovor = await klient.DeleteAsync($"/api/products/{produkt}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return (await otgovor.Content.ReadFromJsonAsync<IztritTyalo>())!.Deleted;
    }

    private static async Task OtkazvaAsync(HttpClient klient, Guid produkt, string sastoyanie)
    {
        using var otgovor = await klient.DeleteAsync($"/api/products/{produkt}");

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("product.not_trashed", (await otgovor.ProblemAsync())?.Code);
        Assert.Equal(sastoyanie, (await klient.ProchetiProduktaAsync(produkt)).Status);
    }

    private static async Task KorigirayAsync(HttpClient klient, Guid variant, int novaNalichnost = 9)
    {
        using var otgovor = await klient.PostAsJsonAsync(
            $"/api/stock/{variant}/adjust",
            new { newStock = novaNalichnost, reason = "Преброяване" });

        otgovor.EnsureSuccessStatusCode();
    }

    /// <summary>Целият път до „Изчерпани“: движение, кошче, изтриване.</summary>
    private async Task IzcherpiAsync(HttpClient klient, Guid produkt, int novaNalichnost = 9)
    {
        await KorigirayAsync(klient, await _fabrika.VariantNaAsync(produkt), novaNalichnost);
        await klient.PremestiVKoshchetoAsync(produkt);

        Assert.False(await IztriyAsync(klient, produkt));
    }

    /// <summary>Без началната наличност: тя не е история (Р206).</summary>
    private Task<int> DvizheniyaAsync(Guid variant) =>
        _fabrika.VBazataAsync(baza =>
            baza.StockMovements.CountAsync(red => red.ProductVariantId == variant
                && red.Kind != StockMovementKind.Initial));

    /// <summary>
    /// Направо в базата: поръчка през магазина винаги оставя и движение, а тук
    /// се проверява точно липсата му.
    /// </summary>
    private Task PorachkaAsync(Guid? produkt, Guid? variant) =>
        _fabrika.VBazataAsync(async baza =>
        {
            var porachka = new Order
            {
                Id = Guid.CreateVersion7(),
                Number = $"PERO-0000-{Random.Shared.Next(100000, 999999)}",
                Email = $"iz-{Guid.NewGuid():N}@pero.test",
                AccessToken = Guid.NewGuid().ToString("N"),
            };

            baza.Orders.Add(porachka);
            baza.OrderItems.Add(new OrderItem
            {
                Id = Guid.CreateVersion7(),
                OrderId = porachka.Id,
                ProductId = produkt,
                ProductVariantId = variant,
                ProductName = "Стара поръчка",
                Quantity = 1,
            });

            return await baza.SaveChangesAsync();
        });

    private static async Task<StockPage> SkladAsync(HttpClient klient, string tarsene) =>
        (await klient.GetFromJsonAsync<StockPage>($"/api/stock?q={tarsene}"))!;

    private static async Task<LowStockRow[]> NiskaNalichnostAsync(HttpClient klient) =>
        (await klient.GetFromJsonAsync<LowStockRow[]>("/api/stock/low"))!;
}
