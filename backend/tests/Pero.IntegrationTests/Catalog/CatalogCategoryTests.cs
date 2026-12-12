using System.Net;
using System.Net.Http.Json;
using Pero.Domain.Common;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Категорийната страница (Етап 7.2): какво връща, какво НЕ връща и какво
/// носи картата.
///
/// Всичко е АНОНИМНО — публичният каталог не иска токен. Това е и първата
/// проверка във всеки тест: заявката минава без заглавка за вход.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CatalogCategoryTests
{
    private readonly PeroApiFactory _fabrika;

    public CatalogCategoryTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Stranicata_se_otvarya_anonimno_i_vrashta_produktite_ot_poddarvoto()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.KoreniyaSlug);

        Assert.Equal("Писалки k7", stranica.Title);
        Assert.Equal(scena.KoreniyaId, stranica.CategoryId);

        // Коренът вижда и продуктите на децата си: четири в „Перодръжки“,
        // един в скритата подкатегория и шейсет в „Ролери“.
        Assert.Equal(65, stranica.Total);
    }

    [Fact]
    public async Task Chernova_i_skrit_produkt_ne_vlizat_v_spisaka()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);

        var slugove = stranica.Items.Select(karta => karta.Slug).ToList();

        Assert.DoesNotContain($"{KatalogScenata.Prefiks}-chernova", slugove);
        Assert.DoesNotContain($"{KatalogScenata.Prefiks}-skrit", slugove);
        Assert.Equal(4, stranica.Total);
    }

    [Fact]
    public async Task Nepoznata_kategoriya_dava_404()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/catalog/category/nyama-takava-k7");

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.Equal("catalog.category_not_found", problem?.Code);
    }

    [Fact]
    public async Task Trohite_sa_ot_korena_nadolu()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);

        Assert.Equal(2, stranica.Breadcrumbs.Length);
        Assert.Equal("Писалки k7", stranica.Breadcrumbs[0].Name);
        Assert.Equal("Перодръжки k7", stranica.Breadcrumbs[1].Name);
        Assert.Equal($"/kategoriya/{scena.KoreniyaSlug}", stranica.Breadcrumbs[0].Url);
    }

    /// <summary>Критерий 8: скритата подкатегория не се явява като плочка.</summary>
    [Fact]
    public async Task Skritata_podkategoriya_ne_e_plochka_a_sasednite_sa_bez_samata_stranica()
    {
        var (klient, scena) = await ScenaAsync();

        var koren = await StranicaAsync(klient, scena.KoreniyaSlug);
        var plochki = koren.Subcategories.Select(plochka => plochka.Slug).ToList();

        Assert.Contains(scena.PeroderzhkiSlug, plochki);
        Assert.Contains(scena.RoleriSlug, plochki);
        Assert.DoesNotContain(scena.SkritaSlug, plochki);

        var dete = await StranicaAsync(klient, scena.PeroderzhkiSlug);
        var sasedni = dete.Siblings.Select(plochka => plochka.Slug).ToList();

        Assert.Contains(scena.RoleriSlug, sasedni);
        Assert.DoesNotContain(scena.PeroderzhkiSlug, sasedni);
        Assert.Empty(dete.Subcategories);
    }

    [Fact]
    public async Task Plochkata_nosi_broya_na_produktite_v_poddarvoto_si()
    {
        var (klient, scena) = await ScenaAsync();

        var koren = await StranicaAsync(klient, scena.KoreniyaSlug);

        var roleri = koren.Subcategories.Single(plochka => plochka.Slug == scena.RoleriSlug);

        Assert.Equal(60, roleri.ProductCount);
    }

    /// <summary>
    /// Р71: горе влизат най-много две изречения, останалото пада под списъка.
    /// Това е отговорът на 336-те пиксела SEO текст над филтрите у конкурента.
    /// </summary>
    [Fact]
    public async Task Vavedenieto_e_nay_mnogo_dve_izrecheniya_a_ostatakat_e_pod_spisaka()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.KoreniyaSlug);

        Assert.Equal(
            "Класически писалки с перо. Втора част от въведението.",
            stranica.Intro);

        Assert.NotNull(stranica.BelowContent);
        Assert.StartsWith("Трета", stranica.BelowContent);
        Assert.DoesNotContain("Класически", stranica.BelowContent);
    }

    [Fact]
    public async Task Kategoriya_bez_opisanie_ne_vrashta_prazen_abzac()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);

        Assert.Null(stranica.Intro);
        Assert.Null(stranica.BelowContent);
    }

    /// <summary>
    /// Критерий 12, първата половина: различни цени по варианти дават
    /// ДИАПАЗОН, еднаквите — точна цена. Р69.
    /// </summary>
    [Fact]
    public async Task Kartata_pokazva_diapazon_pri_razlichni_varianti()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);

        var a = stranica.Items.Single(karta => karta.Id == scena.PisalkaAId);

        Assert.True(a.IsPriceRange);
        Assert.Equal(40m, a.MinPrice);
        Assert.Equal(60m, a.MaxPrice);

        var b = stranica.Items.Single(karta => karta.Id == scena.PisalkaBId);

        Assert.False(b.IsPriceRange);
        Assert.Equal(120m, b.MinPrice);
        Assert.Equal(120m, b.MaxPrice);
    }

    /// <summary>
    /// Двойното обозначаване (Р48, Р69) се смята на СЪРВЪРА: страницата се
    /// рендира и без JavaScript, значи левовете трябва да са в HTML-а.
    /// </summary>
    [Fact]
    public async Task Levovete_sa_v_otgovora_a_ne_se_smyatat_v_brauzara()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);
        var b = stranica.Items.Single(karta => karta.Id == scena.PisalkaBId);

        Assert.Equal(Money.Leva(120m), b.MinPriceBgn);
        Assert.Equal(234.70m, b.MinPriceBgn);
    }

    /// <summary>Критерий 12, втората половина: нулева наличност е „Изчерпан“.</summary>
    [Fact]
    public async Task Izcherpaniyat_produkt_go_kazva_a_chastichno_izcherpaniyat_ne()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);

        Assert.False(stranica.Items.Single(karta => karta.Id == scena.PisalkaCId).InStock);

        // Писалка A има изчерпан СИН вариант, но черният е наличен — продуктът
        // е наличен, а мострата на синьото е изчерпана.
        var a = stranica.Items.Single(karta => karta.Id == scena.PisalkaAId);

        Assert.True(a.InStock);
    }

    /// <summary>
    /// Р68: мострите идват от вариантите, един цвят влиза веднъж, а
    /// изчерпаният цвят се вижда като изчерпан, вместо да изчезне.
    /// </summary>
    [Fact]
    public async Task Mostrite_sa_ot_variantite_i_izcherpaniyat_cvyat_se_vizhda()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);
        var a = stranica.Items.Single(karta => karta.Id == scena.PisalkaAId);

        Assert.Equal(2, a.Swatches.Length);
        Assert.Equal(0, a.MoreSwatches);

        var cheren = a.Swatches.Single(mostra => mostra.AttributeValueId == scena.CherenId);
        var sin = a.Swatches.Single(mostra => mostra.AttributeValueId == scena.SinId);

        Assert.True(cheren.InStock);
        Assert.False(sin.InStock);
        Assert.Equal("#141413", cheren.SwatchHex);
    }

    /// <summary>
    /// Продукт без ос по цвят няма мостри — и това не е грешка: патрончето
    /// се продава в един вид.
    /// </summary>
    [Fact]
    public async Task Produkt_bez_os_po_cvyat_nyama_mostri()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);
        var patronche = stranica.Items.Single(karta => karta.Id == scena.PatroncheId);

        Assert.Empty(patronche.Swatches);
        Assert.Equal(0, patronche.MoreSwatches);
    }

    /// <summary>
    /// Свойствата в картата идват от набора на категорията (Р37) и са най-
    /// много три. Числото носи единицата си, защото таблицата пази „31“, а не
    /// „31 г“ (Р36).
    /// </summary>
    [Fact]
    public async Task Svoystvata_v_kartata_sa_ot_nabora_na_kategoriyata()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);
        var a = stranica.Items.Single(karta => karta.Id == scena.PisalkaAId);

        Assert.True(a.Specs.Length <= 3);
        Assert.Contains(a.Specs, red => red.Label == "Материал k7" && red.Value == "Месинг");
        Assert.Contains(a.Specs, red => red.Label == "Тегло k7" && red.Value == "31 г");
    }

    /// <summary>
    /// Втората снимка е за посочване с мишка. Продукт с една снимка не носи
    /// втора — картата тогава просто не сменя снимката.
    /// </summary>
    [Fact]
    public async Task Vtorata_snimka_vliza_samo_ako_ya_ima()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);

        var a = stranica.Items.Single(karta => karta.Id == scena.PisalkaAId);

        Assert.NotNull(a.ImageMediaAssetId);
        Assert.NotNull(a.HoverImageMediaAssetId);
        Assert.Equal("Писалка A отпред", a.ImageAlt);

        var b = stranica.Items.Single(karta => karta.Id == scena.PisalkaBId);

        Assert.Null(b.ImageMediaAssetId);
        Assert.Null(b.HoverImageMediaAssetId);
    }

    [Fact]
    public async Task Kartata_vodi_do_produktovata_stranica()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PeroderzhkiSlug);
        var b = stranica.Items.Single(karta => karta.Id == scena.PisalkaBId);

        Assert.Equal($"/produkt/{b.Slug}", b.Url);
        Assert.Equal("Марка k7", b.BrandName);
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
