using System.Net;
using System.Net.Http.Json;
using Pero.Domain.Common;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Секциите на продуктовата страница (Етап 8.4): кои се показват, кои
/// отпадат и защо — плюс трите отказа.
///
/// Матрицата 11.3 е покрита с единични тестове
/// (<c>ProductSectionsTests</c>); тук се проверява, че услугата я ПИТА с
/// верните факти. Двете са различни неща: чиста функция, която казва вярното
/// за грешни факти, пак дава грешна страница.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductPageSectionsTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductPageSectionsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Галерията ---------------------------------------------------------

    /// <summary>
    /// Ролята бие ръчната подредба: главната снимка е записана с
    /// `SortOrder = 2`, а излиза първа.
    /// </summary>
    [Fact]
    public async Task Glavnata_snimka_e_parva_i_e_aktivniyat_kadar()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug);

        Assert.Equal(3, stranica.Gallery.Length);
        Assert.Equal("Main", stranica.Gallery[0].Role);
        Assert.Equal(stranica.Gallery[0].Id, stranica.ActiveImageId);
    }

    /// <summary>
    /// „Мащабна референция“ казва повече от „снимка 2 от 3“ — а при точки
    /// вместо миниатюри 50% от участниците не намират останалите снимки.
    /// </summary>
    [Fact]
    public async Task Rolyata_idva_s_etiketa_si_za_ekranniya_chetec()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug);
        var mashtabna = stranica.Gallery.First(snimka => snimka.Role == "Scale");

        Assert.Equal("Мащабна референция", mashtabna.RoleLabel);
        Assert.Null(stranica.Gallery.First(snimka => snimka.Role is null).RoleLabel);
    }

    // --- Спецификациите и акцентите ----------------------------------------

    /// <summary>
    /// Р80: акцентът не е ново съдържание, а същото свойство на по-видно
    /// място. Затова всеки акцент стои И в таблицата.
    /// </summary>
    [Fact]
    public async Task Akcentite_sa_svoystva_koito_stoyat_i_v_tablicata()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug);
        var vsichki = stranica.Specs.SelectMany(grupa => grupa.Rows).ToList();

        Assert.Equal(2, stranica.Highlights.Length);

        foreach (var akcent in stranica.Highlights)
        {
            Assert.Contains(vsichki, red => red.Label == akcent.Label && red.IsHighlight);
        }
    }

    /// <summary>
    /// Групата идва от `AttributeGroups` (Етап 4); ред без група отива в
    /// „Общи“ — празна група със заглавие е същият дефект като празна секция.
    /// </summary>
    [Fact]
    public async Task Specifikaciite_sa_grupirani_a_bezgrupnite_sa_v_obshti()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug);
        var imena = stranica.Specs.Select(grupa => grupa.Name).ToList();

        Assert.Contains("Перо k8", imena);
        Assert.Contains("Общи", imena);
    }

    /// <summary>
    /// Р36: спецификацията пази „139“, а не „139 мм“ — числото трябва да се
    /// сортира и филтрира. Единицата се слепва при показване.
    /// </summary>
    [Fact]
    public async Task Edinicata_se_slepva_pri_pokazvane()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug);
        var dalzhina = stranica.Specs
            .SelectMany(grupa => grupa.Rows)
            .First(red => red.Label.StartsWith("Дължина", StringComparison.Ordinal));

        Assert.Equal("139 мм", dalzhina.Value);
    }

    // --- Матрицата 11.3 ----------------------------------------------------

    /// <summary>
    /// Критерий 12: консуматив НЕ показва гравиране, дори отметката да е
    /// вдигната в панела — типът бие съдържанието.
    /// </summary>
    [Fact]
    public async Task Konsumativat_nyama_gravirane_dori_otmetnato()
    {
        var (klient, scena) = await ScenaAsync();

        var patronche = await StranicaAsync(klient, scena.PatroncheSlug);

        Assert.DoesNotContain("Engraving", patronche.Sections);
        Assert.Null(patronche.Engraving);
    }

    [Fact]
    public async Task Pisalkata_pokazva_gravirane_s_usloviyata_mu()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug);

        Assert.Contains("Engraving", stranica.Sections);
        Assert.Equal(26, stranica.Engraving!.MaxChars);
        Assert.Equal(12m, stranica.Engraving.Price);
        Assert.Equal(2, stranica.Engraving.ExtraDays);
    }

    /// <summary>
    /// Критерий 12 и Р44: едни и същи редове, прочетени в двете посоки.
    /// Инструментът пита „кои консумативи стават за мен“, консумативът — „за
    /// кои инструменти ставам аз“.
    /// </summary>
    [Fact]
    public async Task Savmestimostta_se_chete_v_dvete_posoki()
    {
        var (klient, scena) = await ScenaAsync();

        var pisalka = await StranicaAsync(klient, scena.PisalkaSlug);
        var patronche = await StranicaAsync(klient, scena.PatroncheSlug);

        Assert.Contains("Compatible", pisalka.Sections);
        Assert.Contains(pisalka.Compatible, karta => karta.Slug == scena.PatroncheSlug);
        Assert.Empty(pisalka.FitsWith);

        Assert.Contains("FitsWith", patronche.Sections);
        Assert.Contains(patronche.FitsWith, karta => karta.Slug == scena.PisalkaSlug);
        Assert.Empty(patronche.Compatible);
    }

    /// <summary>
    /// Най-слабият случай от проучването: аксесоар без оси, без акценти и без
    /// съвместимост. Нито една от секциите с правило не се показва — това е
    /// цялата причина матрицата да съществува.
    /// </summary>
    [Fact]
    public async Task Nay_slabiyat_sluchay_ne_pokazva_prazni_sekcii()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.AksesoarSlug);

        Assert.DoesNotContain("Variants", stranica.Sections);
        Assert.DoesNotContain("Engraving", stranica.Sections);
        Assert.DoesNotContain("Highlights", stranica.Sections);
        Assert.DoesNotContain("Compatible", stranica.Sections);
        Assert.False(stranica.HasVariantChoice);
        Assert.Empty(stranica.Axes);
    }

    /// <summary>
    /// Р81: помощният текст на оста (Р31, от Етап 4) най-после има къде да се
    /// покаже — секция 11 „помощ при избора“, която само 2 от 9 прегледани
    /// сайта имат.
    /// </summary>
    [Fact]
    public async Task Pomoshtniyat_tekst_na_osta_stiga_do_stranicata()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug);

        Assert.Contains("ChoiceHelp", stranica.Sections);
        Assert.All(stranica.Axes, os => Assert.False(string.IsNullOrWhiteSpace(os.HelpText)));
    }

    // --- Алтернативите -----------------------------------------------------

    /// <summary>
    /// Р82: същата категория, подредени по близост на цената. Самият продукт
    /// не е сред тях, а свалените и чернови не влизат.
    /// </summary>
    [Fact]
    public async Task Alternativite_sa_ot_sashtata_kategoriya_bez_samiya_produkt()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.PisalkaSlug);
        var slugove = stranica.Alternatives.Select(karta => karta.Slug).ToList();

        Assert.Contains("Alternatives", stranica.Sections);
        Assert.DoesNotContain(scena.PisalkaSlug, slugove);
        Assert.DoesNotContain(scena.SvalenSlug, slugove);
        Assert.DoesNotContain(scena.ChernovaSlug, slugove);

        // Другата писалка е 105 при 100 — тя е най-близката по цена и затова
        // е първа.
        Assert.Equal(scena.DrugaPisalkaSlug, slugove[0]);
    }

    // --- Трите отказа ------------------------------------------------------

    [Fact]
    public async Task Nepoznat_adres_dava_404()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/catalog/product/k8-nyama-go");
        var problem = await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>();

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
        Assert.Equal("catalog.product_not_found", problem!.Code);
    }

    /// <summary>
    /// Критерий 8 и Р41: свален от продажба продукт връща **410**, не 404.
    /// 404 казва на търсачката „сгрешил си адреса“, а истината е „беше тук и
    /// няма да се върне“.
    /// </summary>
    [Fact]
    public async Task Svaleniyat_ot_prodazhba_dava_410()
    {
        var (klient, scena) = await ScenaAsync();

        using var otgovor = await klient.GetAsync($"/api/catalog/product/{scena.SvalenSlug}");
        var problem = await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>();

        Assert.Equal(HttpStatusCode.Gone, otgovor.StatusCode);
        Assert.Equal("catalog.product_withdrawn", problem!.Code);
    }

    /// <summary>
    /// Черновата НЕ е отказ: адресът ѝ връща страница, за да може човекът да
    /// я види, преди да публикува. `noindex` я пази от търсачките — същото
    /// правило като в Етап 6.
    /// </summary>
    [Fact]
    public async Task Chernovata_se_otvarya_a_ne_otkazva()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await StranicaAsync(klient, scena.ChernovaSlug);

        Assert.Equal("Чернова k8", stranica.Name);
    }

    private async Task<(HttpClient Klient, ProduktScena Scena)> ScenaAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var scena = await ProduktScenata.Vzemi(_fabrika);

        return (klient, scena);
    }

    private static async Task<VitrinaProduktTyalo> StranicaAsync(HttpClient klient, string slug)
    {
        using var otgovor = await klient.GetAsync($"/api/catalog/product/{slug}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<VitrinaProduktTyalo>()
            ?? throw new InvalidOperationException("Страницата не върна тяло.");
    }
}
