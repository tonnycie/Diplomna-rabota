using System.Net;
using System.Net.Http.Json;
using Pero.Domain.Catalog;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Подредбата и страницирането (Етап 7.4).
///
/// „Ролери k7“ е категорията с шейсет продукта и цени 11…70 € — тя мери и
/// страницирането, и двете подредби по цена. „Перодръжки k7“ мери
/// „Препоръчани“, защото там има изчерпан продукт и втори тип.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CatalogSortingTests
{
    private readonly PeroApiFactory _fabrika;

    public CatalogSortingTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    /// <summary>
    /// Критерий 1: 60+ продукта, 48 на страница, втората носи остатъка.
    /// Числото е от Р62 — Baymard иска 50–150 на десктоп, а 48 се дели на 2,
    /// 3 и 4, значи последният ред е пълен при трите ширини на макета.
    /// </summary>
    [Fact]
    public async Task Parvata_stranica_e_48_a_vtorata_nosi_ostatakat()
    {
        var (klient, scena) = await ScenaAsync();

        var parva = await StranicaAsync(klient, scena.RoleriSlug);

        Assert.Equal(60, parva.Total);
        Assert.Equal(CatalogLimits.ProduktiNaStranica, parva.PageSize);
        Assert.Equal(48, parva.Items.Length);
        Assert.Equal(1, parva.Page);
        Assert.Equal(2, parva.Pages);

        var vtora = await StranicaAsync(klient, scena.RoleriSlug, "page=2");

        Assert.Equal(12, vtora.Items.Length);
        Assert.Equal(2, vtora.Page);

        // Двете страници не се застъпват: това е проверката, че подредбата е
        // устойчива — инак „Зареди още“ би показал един продукт два пъти.
        var parvi = parva.Items.Select(karta => karta.Id).ToHashSet();

        Assert.DoesNotContain(vtora.Items[0].Id, parvi);
    }

    /// <summary>
    /// Страница извън последната не е грешка, а последната страница: адрес
    /// `?page=999` идва от стар отметнат линк, а 400 за него не помага на
    /// никого.
    /// </summary>
    [Fact]
    public async Task Stranica_izvan_poslednata_se_svezhda_do_neya()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.RoleriSlug, "page=999");

        Assert.Equal(2, stranica.Page);
        Assert.Equal(12, stranica.Items.Length);
    }

    [Fact]
    public async Task Podredbite_sa_chetiri_i_tekushtata_se_kazva()
    {
        var (klient, scena) = await ScenaAsync();

        var podrazbirane = await StranicaAsync(klient, scena.RoleriSlug);

        Assert.Equal(4, podrazbirane.Sorts.Length);
        Assert.Equal(CatalogSort.Recommended, podrazbirane.Sort);
        Assert.True(podrazbirane.Sorts[0].Selected);
        Assert.DoesNotContain(podrazbirane.Sorts, red => red.Label.Contains("Подреди"));

        var poCena = await StranicaAsync(klient, scena.RoleriSlug, "sort=cena-nagore");

        Assert.Equal(CatalogSort.PriceAsc, poCena.Sort);
        Assert.True(poCena.Sorts.Single(red => red.Value == CatalogSort.PriceAsc).Selected);
    }

    /// <summary>Критерий 6, първата половина: двете подредби по цена са обратни.</summary>
    [Fact]
    public async Task Cena_nagore_i_nadolu_davat_obratni_spisaci()
    {
        var (klient, scena) = await ScenaAsync();

        var nagore = await StranicaAsync(klient, scena.RoleriSlug, "sort=cena-nagore");
        var nadolu = await StranicaAsync(klient, scena.RoleriSlug, "sort=cena-nadolu");

        Assert.Equal(11m, nagore.Items[0].MinPrice);
        Assert.Equal(70m, nadolu.Items[0].MinPrice);

        // Цените надолу по първата страница: от 70 до 23.
        var ceni = nadolu.Items.Select(karta => karta.MinPrice).ToList();

        Assert.Equal(ceni.OrderByDescending(cena => cena).ToList(), ceni);

        var nagoreCeni = nagore.Items.Select(karta => karta.MinPrice).ToList();

        Assert.Equal(nagoreCeni.OrderBy(cena => cena).ToList(), nagoreCeni);
    }

    /// <summary>
    /// Подредбата по цена ползва НАЙ-МАЛКАТА цена на продукта — същото
    /// число, което картата показва като „от 40,00 €“. Писалка A (40 и 60) е
    /// пред Писалка B (120), макар че горната ѝ граница е по-близо до нея.
    /// </summary>
    [Fact]
    public async Task Podredbata_polzva_nay_malkata_cena_na_produkta()
    {
        var (klient, scena) = await ScenaAsync();

        var nagore = await StranicaAsync(klient, scena.PeroderzhkiSlug, "sort=cena-nagore");
        var red = nagore.Items.Select(karta => karta.Id).ToList();

        Assert.Equal(
            [scena.PatroncheId, scena.PisalkaAId, scena.PisalkaBId, scena.PisalkaCId],
            red);
    }

    /// <summary>
    /// Критерий 6, втората половина: „Препоръчани“ показва наличните първи.
    /// Писалка C е изчерпана и затова е последна, макар да е по-нова от A и B.
    /// </summary>
    [Fact]
    public async Task Preporachani_slaga_nalichnite_predi_izcherpanite()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug, "sort=preporachani");
        var red = stranica.Items.Select(karta => karta.Id).ToList();

        Assert.Equal(scena.PisalkaCId, red[^1]);
        Assert.True(stranica.Items[0].InStock);
    }

    /// <summary>
    /// О24: разреждането по тип вкарва рядкия тип горе. Патрончето е
    /// единственият консуматив и е НАЙ-НОВОТО в своя тип, значи влиза на
    /// първа позиция — а трите писалки се нареждат след него по своя номер.
    /// </summary>
    [Fact]
    public async Task Preporachani_razrezhda_po_tip()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug, "sort=preporachani");
        var red = stranica.Items.Select(karta => karta.Id).ToList();

        // Патрончето (консуматив, №1 в своя тип, налично) и Писалка B
        // (инструмент, №1 сред наличните инструменти по дата) са първите две.
        Assert.Contains(scena.PatroncheId, red.Take(2));
        Assert.Contains(scena.PisalkaBId, red.Take(2));
    }

    [Fact]
    public async Task Nay_novi_podrezhda_po_datata_na_publikuvane()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug, "sort=nay-novi");
        var red = stranica.Items.Select(karta => karta.Id).ToList();

        // Сцената публикува A на ден 1, B на 2, C на 3, патрончето на 4.
        Assert.Equal(
            [scena.PatroncheId, scena.PisalkaCId, scena.PisalkaBId, scena.PisalkaAId],
            red);
    }

    /// <summary>
    /// Непозната подредба е 400, не тиха подредба по подразбиране: адрес с
    /// `?sort=populyarnost` показва списък, който посетителят не е поискал, и
    /// той няма как да разбере защо редът не е както очаква.
    /// </summary>
    [Fact]
    public async Task Nepoznata_podredba_dava_400()
    {
        var (klient, scena) = await ScenaAsync();

        using var otgovor = await klient.GetAsync(
            $"/api/catalog/category/{scena.RoleriSlug}?sort=populyarnost");

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("catalog.unknown_sort", (await otgovor.ProblemAsync())?.Code);
    }

    /// <summary>
    /// Филтърът и подредбата се комбинират: страницирането трябва да е върху
    /// ФИЛТРИРАНИЯ набор, не върху целия.
    /// </summary>
    [Fact]
    public async Task Filtarat_i_podredbata_rabotyat_zaedno()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(
            klient,
            scena.RoleriSlug,
            "cena=0-25&sort=cena-nadolu");

        // Ролерите са с цени 11…70; под 25 са 11…24, тоест четиринайсет.
        Assert.Equal(14, stranica.Total);
        Assert.Equal(1, stranica.Pages);
        Assert.Equal(24m, stranica.Items[0].MinPrice);
    }

    private async Task<(HttpClient Klient, KatalogScena Scena)> ScenaAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var scena = await KatalogScenata.Vzemi(_fabrika);

        return (klient, scena);
    }

    private static async Task<KatalogStranicaTyalo> StranicaAsync(
        HttpClient klient,
        string slug,
        string? parametri = null)
    {
        using var otgovor = await klient.GetAsync(
            $"/api/catalog/category/{slug}{(parametri is null ? string.Empty : "?" + parametri)}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<KatalogStranicaTyalo>()
            ?? throw new InvalidOperationException("Каталогът не върна тяло.");
    }
}
