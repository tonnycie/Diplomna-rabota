using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Обхватите на списъка (Етап 8.5, решение Р83): марка, серия и таг минават
/// по същия път като категорията.
///
/// Етап 7 остави тези три адреса със заглавие и канонически адрес, но без
/// съдържание — картата на сайта вече ги сочеше. Тук дългът се затваря.
///
/// Твърденията са за ФОРМАТА и за обхвата, не за броячите: сцената на
/// продуктовата страница е обща, а тест, който закове „точно пет продукта“,
/// пада, щом друг тест добави шести.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CatalogScopeTests
{
    private readonly PeroApiFactory _fabrika;

    public CatalogScopeTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Markata_vrashta_samo_svoite_produkti()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await SpisakAsync(klient, $"/api/catalog/brand/{scena.MarkaSlug}");

        Assert.Equal("Марка k8", stranica.Title);
        Assert.Contains(stranica.Items, karta => karta.Slug == scena.PisalkaSlug);
        Assert.All(stranica.Items, karta => Assert.Equal("Марка k8", karta.BrandName));
    }

    /// <summary>
    /// Свалените и черновите не влизат в нито един обхват: списъкът винаги
    /// тръгва от публикуваните.
    /// </summary>
    [Fact]
    public async Task Chernova_i_svalen_ne_vlizat_v_obhvata()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await SpisakAsync(klient, $"/api/catalog/brand/{scena.MarkaSlug}");
        var slugove = stranica.Items.Select(karta => karta.Slug).ToList();

        Assert.DoesNotContain(scena.SvalenSlug, slugove);
        Assert.DoesNotContain(scena.ChernovaSlug, slugove);
    }

    /// <summary>
    /// Р20: slug-ът на серията е уникален само в рамките на марката, затова
    /// адресът ѝ стои ПОД марката и условието пита за двете наведнъж.
    /// </summary>
    [Fact]
    public async Task Seriyata_zhivee_pod_markata_si()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await SpisakAsync(
            klient, $"/api/catalog/brand/{scena.MarkaSlug}/{scena.SeriyaSlug}");

        Assert.Single(stranica.Items);
        Assert.Equal(scena.PisalkaSlug, stranica.Items[0].Slug);
    }

    [Fact]
    public async Task Seriya_pod_chuzhda_marka_dava_404()
    {
        var (klient, scena) = await ScenaAsync();

        using var otgovor = await klient.GetAsync(
            $"/api/catalog/brand/k8-nyama-takava/{scena.SeriyaSlug}");

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
    }

    /// <summary>
    /// Марковата страница носи и логото (Етап 4 на задачата „Марки“): името,
    /// описанието и продуктите ги имаше, логото е единственото ново. Другите
    /// обхвати нямат лого — полето е само на марковия.
    /// </summary>
    [Fact]
    public async Task Markovata_stranica_nosi_logoto_a_tarseneto_ne()
    {
        var (klient, scena) = await ScenaAsync();

        var logo = Guid.CreateVersion7();

        await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();
            var marka = await baza.Brands.SingleAsync(red => red.Slug == scena.MarkaSlug);

            marka.LogoMediaAssetId = logo;

            await baza.SaveChangesAsync();
        });

        var stranica = await SpisakAsync(klient, $"/api/catalog/brand/{scena.MarkaSlug}");

        Assert.Equal(logo, stranica.LogoMediaAssetId);

        var tarsene = await SpisakAsync(klient, "/api/catalog/search");

        Assert.Null(tarsene.LogoMediaAssetId);
    }

    [Fact]
    public async Task Nepoznata_marka_dava_404_s_koda_si()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/catalog/brand/k8-nyama-ya");
        var problem = await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>();

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
        Assert.Equal("catalog.scope_not_found", problem!.Code);
    }

    [Fact]
    public async Task Nepoznat_vid_tag_dava_404()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/catalog/tag/nyama-takav-vid/podarak");

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
    }

    /// <summary>
    /// Обхватът е различен, решетката е същата: витрината рисува една и съща
    /// страница и не знае по какво е филтрирано. Точно това иска Р83.
    /// </summary>
    [Fact]
    public async Task Obhvatat_vrashta_sashtata_forma_kato_kategoriyata()
    {
        var (klient, scena) = await ScenaAsync();

        var marka = await SpisakAsync(klient, $"/api/catalog/brand/{scena.MarkaSlug}");

        Assert.NotEmpty(marka.Sorts);
        Assert.Equal("preporachani", marka.Sort);
        Assert.Equal(48, marka.PageSize);
        Assert.Equal($"/marka/{scena.MarkaSlug}", marka.Path);
        Assert.Empty(marka.Subcategories);
    }

    /// <summary>
    /// Филтрите работят и в обхвата: наборът на категорията го няма, значи
    /// фасетите са „всички филтруеми“, както при търсенето.
    /// </summary>
    [Fact]
    public async Task Filtrite_rabotyat_i_v_obhvata()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await SpisakAsync(klient, $"/api/catalog/brand/{scena.MarkaSlug}");

        Assert.NotEmpty(stranica.Facets);
    }

    [Fact]
    public async Task Trohite_na_seriyata_vodyat_prez_markata()
    {
        var (klient, scena) = await ScenaAsync();

        var stranica = await SpisakAsync(
            klient, $"/api/catalog/brand/{scena.MarkaSlug}/{scena.SeriyaSlug}");

        var adresi = stranica.Breadcrumbs.Select(troha => troha.Url).ToList();

        Assert.Equal($"/marka/{scena.MarkaSlug}", adresi[0]);
        Assert.Equal($"/marka/{scena.MarkaSlug}/{scena.SeriyaSlug}", adresi[1]);
    }

    private async Task<(HttpClient Klient, ProduktScena Scena)> ScenaAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var scena = await ProduktScenata.Vzemi(_fabrika);

        return (klient, scena);
    }

    private static async Task<KatalogStranicaTyalo> SpisakAsync(HttpClient klient, string adres)
    {
        using var otgovor = await klient.GetAsync(adres);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<KatalogStranicaTyalo>()
            ?? throw new InvalidOperationException("Обхватът не върна тяло.");
    }
}
