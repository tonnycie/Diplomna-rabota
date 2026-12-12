using System.Net;
using System.Net.Http.Json;
using Pero.Domain.Catalog;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Търсенето и подсказките (Етап 7.5).
///
/// Заглушката `TemporaryCatalog` от Етап 0 отпадна заедно с
/// `/api/search/suggest`: подсказките идват от базата, на адрес
/// `/api/catalog/suggest`. Хедърът ползва същия отговор.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CatalogSearchTests
{
    private readonly PeroApiFactory _fabrika;

    public CatalogSearchTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Tarseneto_po_ime_namira_produkta()
    {
        var (klient, _) = await ScenaAsync();

        var rezultat = await TarseneAsync(klient, "Писалка A k7");

        Assert.Equal(1, rezultat.Total);
        Assert.Equal($"{KatalogScenata.Prefiks}-pisalka-a", rezultat.Items[0].Slug);
    }

    /// <summary>Критерий 10: търсене по артикулен номер намира продукта.</summary>
    [Fact]
    public async Task Tarseneto_po_artikulen_nomer_namira_produkta()
    {
        var (klient, scena) = await ScenaAsync();

        var rezultat = await TarseneAsync(klient, scena.PatroncheSku);

        Assert.Equal(1, rezultat.Total);
        Assert.Equal(scena.PatroncheId, rezultat.Items[0].Id);
    }

    [Fact]
    public async Task Tarseneto_namira_i_po_kratko_opisanie()
    {
        var (klient, scena) = await ScenaAsync();

        var rezultat = await TarseneAsync(klient, "Кратко описание на Писалка B k7");

        Assert.Equal(1, rezultat.Total);
        Assert.Equal(scena.PisalkaBId, rezultat.Items[0].Id);
    }

    /// <summary>
    /// Главни и малки букви на кирилица дават един резултат. Това е
    /// проверката, че `InvariantGlobalization = false` е останало изключено —
    /// обърнато, сравнението на кирилица в търсенето спира да работи.
    /// </summary>
    [Fact]
    public async Task Kirilicata_se_sravnyava_bez_oglej_na_regista()
    {
        var (klient, _) = await ScenaAsync();

        var malki = await TarseneAsync(klient, "писалка a k7");
        var glavni = await TarseneAsync(klient, "ПИСАЛКА A K7");

        Assert.Equal(1, malki.Total);
        Assert.Equal(malki.Total, glavni.Total);
    }

    [Fact]
    public async Task Rezultatite_ot_tarsene_sa_sas_sashtata_reshetka_i_podredba()
    {
        var (klient, _) = await ScenaAsync();

        var rezultat = await TarseneAsync(klient, "Ролер", "sort=cena-nagore");

        Assert.Equal(60, rezultat.Total);
        Assert.Equal(48, rezultat.Items.Length);
        Assert.Equal(11m, rezultat.Items[0].MinPrice);
        Assert.Equal(4, rezultat.Sorts.Length);
        Assert.Equal("/tarsene", rezultat.Path);
    }

    /// <summary>
    /// Търсенето няма категория, значи няма чий набор филтри да вземе — но
    /// филтруемите атрибути са едни и същи за магазина и фасетите излизат
    /// от тях. Фасет без нито едно попадение не се рисува.
    /// </summary>
    [Fact]
    public async Task Tarseneto_ima_filtri_i_te_se_prilagat()
    {
        var (klient, scena) = await ScenaAsync();

        // Заявката е „Писалка k7“ по ИД-тата на сцената, а не брой: тестовата
        // база е обща за целия набор и други тестове също създават продукти
        // с „Писалка“ в името. Твърдение за ОБЩ брой тук минава, когато
        // тестът е сам, и пада в пълния пуск — вече се случи веднъж.
        var vsichki = await TarseneAsync(klient, "Писалка");
        var klyuchove = vsichki.Facets.Select(faset => faset.Key).ToList();
        var namereni = vsichki.Items.Select(karta => karta.Id).ToList();

        Assert.Contains($"{KatalogScenata.Prefiks}-cvyat", klyuchove);
        Assert.Contains(scena.PisalkaAId, namereni);
        Assert.Contains(scena.PisalkaBId, namereni);
        Assert.Contains(scena.PisalkaCId, namereni);

        // Зеленият цвят е стойност само от сцената, значи филтърът я свежда
        // до един продукт, независимо какво още има в базата.
        var zeleni = await TarseneAsync(
            klient, "Писалка", $"{KatalogScenata.Prefiks}-cvyat=zelen");

        Assert.Equal(1, zeleni.Total);
        Assert.Equal(scena.PisalkaCId, zeleni.Items[0].Id);
    }

    /// <summary>
    /// При търсене картата остава без свойства: резултатът е от различни
    /// категории и общ набор за тях не съществува. По-добре празно, отколкото
    /// „първите три по азбука“.
    /// </summary>
    [Fact]
    public async Task Pri_tarsene_kartata_e_bez_svoystva()
    {
        var (klient, scena) = await ScenaAsync();

        var rezultat = await TarseneAsync(klient, "Писалка A k7");

        Assert.Equal(scena.PisalkaAId, rezultat.Items[0].Id);
        Assert.Empty(rezultat.Items[0].Specs);
    }

    [Fact]
    public async Task Prazna_zayavka_ne_e_greshka_a_vrashta_vsichko_publikuvano()
    {
        var (klient, _) = await ScenaAsync();

        var rezultat = await TarseneAsync(klient, string.Empty);

        Assert.True(rezultat.Total >= 65);
    }

    [Fact]
    public async Task Nishto_ne_se_namira_i_tova_ne_e_greshka()
    {
        var (klient, _) = await ScenaAsync();

        var rezultat = await TarseneAsync(klient, "nyama-takava-duma-k7");

        Assert.Equal(0, rezultat.Total);
        Assert.Empty(rezultat.Items);

        // Без филтри празният резултат не предлага: тук няма какво да се
        // махне, за да се появи нещо.
        Assert.Empty(rezultat.Suggestions);
    }

    /// <summary>
    /// Прагът от три знака: под него подсказките са празни, не „всичко“.
    /// Две букви съвпадат с половин каталог и панелът става шум.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("пи")]
    [InlineData("  п ")]
    public async Task Pod_tri_znaka_podskazki_nyama(string zayavka)
    {
        var (klient, _) = await ScenaAsync();

        var podskazki = await PodskazkiAsync(klient, zayavka);

        Assert.Empty(podskazki.Products);
        Assert.Empty(podskazki.Categories);
        Assert.Empty(podskazki.Brands);
    }

    [Fact]
    public async Task Podskazkite_sa_v_tri_grupi_s_tavani()
    {
        var (klient, _) = await ScenaAsync();

        var podskazki = await PodskazkiAsync(klient, "k7");

        Assert.True(podskazki.Products.Length <= CatalogLimits.PodskazkiProdukti);
        Assert.True(podskazki.Categories.Length <= CatalogLimits.PodskazkiTaksonomiya);
        Assert.True(podskazki.Brands.Length <= CatalogLimits.PodskazkiTaksonomiya);

        Assert.All(podskazki.Products, red => Assert.Equal("product", red.Kind));
        Assert.All(podskazki.Categories, red => Assert.Equal("category", red.Kind));
        Assert.All(podskazki.Brands, red => Assert.Equal("brand", red.Kind));
    }

    /// <summary>
    /// Подсказката носи име, адрес, етикет за човека и цена с левовете.
    /// Миниатюрата в макета от Етап 0 беше икона — от тук е истинска снимка,
    /// когато продуктът има такава.
    /// </summary>
    [Fact]
    public async Task Podskazkata_za_produkt_nosi_adres_etiket_cena_i_snimka()
    {
        var (klient, _) = await ScenaAsync();

        var podskazki = await PodskazkiAsync(klient, "Писалка A k7");
        var produkt = podskazki.Products.Single();

        Assert.Equal($"/produkt/{KatalogScenata.Prefiks}-pisalka-a", produkt.Url);
        Assert.Equal("Писалка", produkt.Label);
        Assert.Equal(40m, produkt.Price);
        Assert.Equal(78.23m, produkt.PriceBgn);
        Assert.NotNull(produkt.ImageMediaAssetId);
    }

    [Fact]
    public async Task Podskazkite_namirat_i_kategoriya_i_marka()
    {
        var (klient, _) = await ScenaAsync();

        var kategoriya = await PodskazkiAsync(klient, "Перодръжки");
        var marka = await PodskazkiAsync(klient, "Марка k7");

        Assert.Equal("Категория", kategoriya.Categories.Single().Label);
        Assert.Equal(
            $"/kategoriya/{KatalogScenata.Prefiks}-peroderzhki",
            kategoriya.Categories.Single().Url);

        Assert.Equal("Марка", marka.Brands.Single().Label);
        Assert.Equal($"/marka/{KatalogScenata.Prefiks}-marka", marka.Brands.Single().Url);
    }

    /// <summary>
    /// Старият адрес на заглушката вече го няма. Тестът го твърди, за да не
    /// остане мъртва крайна точка, която някой ден ще отговори с измислени
    /// данни — същата поука като при мъртвия механизъм на пренасочванията.
    /// </summary>
    [Fact]
    public async Task Starata_zaglushka_ya_nyama()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/search/suggest?q=писалка");

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
    }

    private async Task<(HttpClient Klient, KatalogScena Scena)> ScenaAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var scena = await KatalogScenata.Vzemi(_fabrika);

        return (klient, scena);
    }

    private static async Task<KatalogStranicaTyalo> TarseneAsync(
        HttpClient klient,
        string zayavka,
        string? parametri = null)
    {
        var adres = $"/api/catalog/search?q={Uri.EscapeDataString(zayavka)}"
            + (parametri is null ? string.Empty : "&" + parametri);

        using var otgovor = await klient.GetAsync(adres);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<KatalogStranicaTyalo>()
            ?? throw new InvalidOperationException("Търсенето не върна тяло.");
    }

    private static async Task<KatalogPodskazkiTyalo> PodskazkiAsync(
        HttpClient klient,
        string zayavka)
    {
        using var otgovor = await klient.GetAsync(
            $"/api/catalog/suggest?q={Uri.EscapeDataString(zayavka)}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<KatalogPodskazkiTyalo>()
            ?? throw new InvalidOperationException("Подсказките не върнаха тяло.");
    }
}
