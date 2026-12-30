using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Catalog;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

// --- Телата на бъндълите, общи за двата тестови класа -----------------------

public sealed record BandalProduktTyalo(Guid Id, string Name);

public sealed record BandalBroyachiTyalo(int All, int Published, int Draft);

public sealed record BandalRedTyalo(
    Guid Id,
    string Title,
    string Status,
    DateTimeOffset CreatedAt,
    int PrimaryDiscountPercent,
    BandalProduktTyalo[] Containing,
    BandalProduktTyalo[] Includes);

public sealed record BandalSpisakTyalo(
    BandalRedTyalo[] Items,
    int Total,
    BandalBroyachiTyalo Counts);

public sealed record BandalElementTyalo(
    Guid ProductId,
    string Name,
    string Status,
    string? ThumbUrl,
    decimal? RegularPrice,
    int DiscountPercent,
    int SortOrder);

public sealed record BandalTyalo(
    Guid Id,
    string Title,
    string Status,
    int PrimaryDiscountPercent,
    bool AllowCustomize,
    bool DefaultChecked,
    bool HideOutOfStock,
    DateTimeOffset CreatedAt,
    BandalElementTyalo[] Items);

public static class BandalPomoshtnitsi
{
    public static object TyaloNaBandal(
        string zaglavie,
        string sastoyanie = "Draft",
        int osnovno = 0,
        bool personalizirane = true,
        bool cheknati = true,
        bool skrivane = false,
        params (Guid Produkt, int Namalenie)[] sastav) => new
        {
            title = zaglavie,
            status = sastoyanie,
            primaryDiscountPercent = osnovno,
            allowCustomize = personalizirane,
            defaultChecked = cheknati,
            hideOutOfStock = skrivane,
            items = sastav
                .Select(red => new { productId = red.Produkt, discountPercent = red.Namalenie })
                .ToArray(),
        };

    public static Task<BandalTyalo> SazdayBandalAsync(this HttpClient klient, object tyalo) =>
        klient.SazdayAsync<BandalTyalo>("/api/bundles", tyalo);

    public static async Task<BandalTyalo> BandalAsync(this HttpClient klient, Guid id) =>
        (await klient.GetFromJsonAsync<BandalTyalo>($"/api/bundles/{id}"))!;

    public static Task<BandalTyalo[]> ZakachiAsync(
        this HttpClient klient, Guid produkt, params Guid[] bandali) =>
        klient.ZapishiAsync<BandalTyalo[]>(
            $"/api/products/{produkt}/bundles", new { bundleIds = bandali });

    public static async Task<BandalTyalo[]> ZakacheniteAsync(this HttpClient klient, Guid produkt) =>
        (await klient.GetFromJsonAsync<BandalTyalo[]>($"/api/products/{produkt}/bundles"))!;

    /// <summary>
    /// Двата записа са еднакви. Не `Assert.Equal` върху целия record:
    /// масивът вътре се сравнява по референция и винаги „се различава“.
    /// </summary>
    public static void SashtiyatBandal(BandalTyalo ochakvan, BandalTyalo nalichen)
    {
        Assert.Equal(ochakvan with { Items = null! }, nalichen with { Items = null! });
        Assert.Equal(ochakvan.Items.AsEnumerable(), nalichen.Items.AsEnumerable());
    }
}

/// <summary>
/// Мениджърът на бъндълите (Р218, Р219): CRUD, списъкът с броячите, `all`,
/// отказите от част В на договора и одитът.
///
/// Предметът е БАЗАТА (И10): записаното е точно пратеното, в неговия ред,
/// разликовият запис не пренаписва наличните редове, а изтриването не
/// оставя осиротели закачания.
/// </summary>
[Collection(ApiCollection.Ime)]
public class BundlesTests
{
    private readonly PeroApiFactory _fabrika;

    public BundlesTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Създаването --------------------------------------------------------

    [Fact]
    public async Task Sazdavane_kato_chernova_vrashta_podrobniya_zapis()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, _) = await TriProduktaAsync(klient, "bn1");

        var bandal = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "Писалка и мастило bn1", osnovno: 15, sastav: [(a.Id, 10), (b.Id, 0)]));

        Assert.Equal("Писалка и мастило bn1", bandal.Title);
        Assert.Equal("Draft", bandal.Status);
        Assert.Equal(15, bandal.PrimaryDiscountPercent);
        Assert.True(bandal.AllowCustomize);
        Assert.True(bandal.DefaultChecked);
        Assert.False(bandal.HideOutOfStock);

        // Редът на `items` в тялото е редът на състава (SortOrder).
        Assert.Equal([a.Id, b.Id], bandal.Items.Select(red => red.ProductId));
        Assert.Equal([0, 1], bandal.Items.Select(red => red.SortOrder));
        Assert.Equal([10, 0], bandal.Items.Select(red => red.DiscountPercent));

        // Редът носи каквото табът показва: име, състояние, редовната цена.
        Assert.Equal(a.Name, bandal.Items[0].Name);
        Assert.Equal("Draft", bandal.Items[0].Status);
        Assert.Equal(ProduktPomoshtnitsi.Cena, bandal.Items[0].RegularPrice);

        // Прочетеното обратно е едно към едно със записаното.
        BandalPomoshtnitsi.SashtiyatBandal(bandal, await klient.BandalAsync(bandal.Id));
    }

    [Fact]
    public async Task Sazdavane_kato_publikuvan_minava_s_produkt()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, _, _) = await TriProduktaAsync(klient, "bn2");

        var bandal = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "Публикуван bn2", sastoyanie: "Published", sastav: [(a.Id, 5)]));

        Assert.Equal("Published", bandal.Status);
        Assert.Equal("Published", (await klient.BandalAsync(bandal.Id)).Status);
    }

    // --- Списъкът -----------------------------------------------------------

    [Fact]
    public async Task Spisakat_nosi_kolonite_broyachite_i_filtara_po_sastoyanie()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, c) = await TriProduktaAsync(klient, "bn3");

        var chernova = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "Чернова bn3", osnovno: 10, sastav: [(b.Id, 0), (a.Id, 10)]));
        var publikuvan = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "Публикуван bn3", sastoyanie: "Published", sastav: [(c.Id, 0)]));

        // „Продукти, съдържащи този бъндъл“ са закачанията.
        await klient.ZakachiAsync(a.Id, publikuvan.Id);
        await klient.ZakachiAsync(b.Id, publikuvan.Id);

        var stranica = (await klient.GetFromJsonAsync<BandalSpisakTyalo>(
            "/api/bundles?search=bn3"))!;

        Assert.Equal(2, stranica.Total);

        var redChernova = stranica.Items.Single(red => red.Id == chernova.Id);
        var redPublikuvan = stranica.Items.Single(red => red.Id == publikuvan.Id);

        // „Бъндълът включва“ е съставът, в реда на състава.
        Assert.Equal([b.Name, a.Name], redChernova.Includes.Select(red => red.Name));
        Assert.Empty(redChernova.Containing);

        // Колоната „Намаление“ носи основния процент на бъндъла.
        Assert.Equal(10, redChernova.PrimaryDiscountPercent);
        Assert.Equal(0, redPublikuvan.PrimaryDiscountPercent);

        // Закачилите го, по име — списък за четене.
        Assert.Equal(
            new[] { a.Name, b.Name }.OrderBy(ime => ime),
            redPublikuvan.Containing.Select(red => red.Name));

        // Броячите са върху цялото, а филтърът цеди само редовете.
        var samoChernovi = (await klient.GetFromJsonAsync<BandalSpisakTyalo>(
            "/api/bundles?search=bn3&status=Draft"))!;

        Assert.Equal([chernova.Id], samoChernovi.Items.Select(red => red.Id));
        Assert.Equal(samoChernovi.Counts, stranica.Counts);
        Assert.True(samoChernovi.Counts.All >= 2);
        Assert.True(samoChernovi.Counts.Published >= 1);
        Assert.True(samoChernovi.Counts.Draft >= 1);
    }

    [Fact]
    public async Task Tarseneto_i_dvete_podredbi_rabotyat()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, _, _) = await TriProduktaAsync(klient, "bn4");

        var barzo = await klient.SazdayBandalAsync(
            BandalPomoshtnitsi.TyaloNaBandal("Апарат bn4", sastav: [(a.Id, 0)]));
        var yavno = await klient.SazdayBandalAsync(
            BandalPomoshtnitsi.TyaloNaBandal("Ябълка bn4", sastav: [(a.Id, 0)]));

        // Датите се нагласят изрично: две създавания в един и същи миг иначе
        // правят „по дата“ хвърляне на монета.
        await _fabrika.VBazataAsync(baza => baza.Bundles
            .Where(red => red.Id == barzo.Id)
            .ExecuteUpdateAsync(red => red.SetProperty(
                bandal => bandal.CreatedAt, DateTimeOffset.Parse("2026-12-01T10:00:00Z"))));
        await _fabrika.VBazataAsync(baza => baza.Bundles
            .Where(red => red.Id == yavno.Id)
            .ExecuteUpdateAsync(red => red.SetProperty(
                bandal => bandal.CreatedAt, DateTimeOffset.Parse("2026-12-02T10:00:00Z"))));

        // Търсенето е по заглавието.
        var tarsene = (await klient.GetFromJsonAsync<BandalSpisakTyalo>(
            "/api/bundles?search=Ябълка bn4"))!;

        Assert.Equal([yavno.Id], tarsene.Items.Select(red => red.Id));

        // По подразбиране: датата, най-новият отгоре.
        var poData = (await klient.GetFromJsonAsync<BandalSpisakTyalo>(
            "/api/bundles?search=bn4"))!;

        Assert.Equal([yavno.Id, barzo.Id], poData.Items.Select(red => red.Id));

        // По заглавие, възходящо: „Апарат“ преди „Ябълка“.
        var poZaglavie = (await klient.GetFromJsonAsync<BandalSpisakTyalo>(
            "/api/bundles?search=bn4&sort=title"))!;

        Assert.Equal([barzo.Id, yavno.Id], poZaglavie.Items.Select(red => red.Id));

        var obratno = (await klient.GetFromJsonAsync<BandalSpisakTyalo>(
            "/api/bundles?search=bn4&sort=title&desc=true"))!;

        Assert.Equal([yavno.Id, barzo.Id], obratno.Items.Select(red => red.Id));
    }

    [Fact]
    public async Task All_vrashta_vsichki_kato_podrobni_zapisi_po_zaglavie()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, _) = await TriProduktaAsync(klient, "bn5");

        var vtori = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "Втори bn5", sastav: [(a.Id, 20), (b.Id, 0)]));
        var parvi = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "Азбучен bn5", sastav: [(b.Id, 0)]));

        var vsichki = (await klient.GetFromJsonAsync<BandalTyalo[]>("/api/bundles/all"))!;
        var moite = vsichki.Where(red => red.Title.Contains("bn5")).ToArray();

        // По заглавие, а всеки е ПОДРОБНИЯТ запис: попъпът „Добави бъндъли“
        // рисува продуктите със снимки и цени, списъчните колони не стигат.
        Assert.Equal([parvi.Id, vtori.Id], moite.Select(red => red.Id));
        Assert.Equal([a.Id, b.Id], moite[1].Items.Select(red => red.ProductId));
        Assert.Equal(ProduktPomoshtnitsi.Cena, moite[1].Items[0].RegularPrice);
        Assert.Equal(20, moite[1].Items[0].DiscountPercent);
    }

    // --- Промяната ----------------------------------------------------------

    [Fact]
    public async Task Promyana_na_zaglavie_i_nastroyki_se_zapisva()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, _, _) = await TriProduktaAsync(klient, "bn6");

        var bandal = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "Старо име bn6", sastav: [(a.Id, 0)]));

        var promenen = await klient.ZapishiAsync<BandalTyalo>(
            $"/api/bundles/{bandal.Id}",
            BandalPomoshtnitsi.TyaloNaBandal(
                "Ново име bn6",
                sastoyanie: "Published",
                osnovno: 30,
                personalizirane: false,
                cheknati: false,
                skrivane: true,
                sastav: [(a.Id, 7)]));

        Assert.Equal(
            ("Ново име bn6", "Published", 30, false, false, true, 7),
            (promenen.Title, promenen.Status, promenen.PrimaryDiscountPercent,
                promenen.AllowCustomize, promenen.DefaultChecked, promenen.HideOutOfStock,
                promenen.Items[0].DiscountPercent));

        BandalPomoshtnitsi.SashtiyatBandal(promenen, await klient.BandalAsync(bandal.Id));

        // „Върни в чернова“ е същият запис с другото състояние.
        var varnat = await klient.ZapishiAsync<BandalTyalo>(
            $"/api/bundles/{bandal.Id}",
            BandalPomoshtnitsi.TyaloNaBandal("Ново име bn6", sastav: [(a.Id, 7)]));

        Assert.Equal("Draft", varnat.Status);
    }

    /// <summary>
    /// Разликовият запис на състава: добавен, махнат, разместен и СМЕНЕНО
    /// намаление на наличен ред — наличният се обновява на място.
    /// </summary>
    [Fact]
    public async Task Razlikoviyat_zapis_na_sastava_pokriva_chetirite_sluchaya()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, c) = await TriProduktaAsync(klient, "bn7");

        var bandal = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "Състав bn7", sastav: [(a.Id, 10), (b.Id, 20)]));

        // Разместени, b с ново намаление, c добавен, a махнат.
        var promenen = await klient.ZapishiAsync<BandalTyalo>(
            $"/api/bundles/{bandal.Id}",
            BandalPomoshtnitsi.TyaloNaBandal("Състав bn7", sastav: [(c.Id, 0), (b.Id, 25)]));

        Assert.Equal([c.Id, b.Id], promenen.Items.Select(red => red.ProductId));
        Assert.Equal([0, 1], promenen.Items.Select(red => red.SortOrder));
        Assert.Equal([0, 25], promenen.Items.Select(red => red.DiscountPercent));

        // И в базата: два реда, без следа от махнатия.
        var redove = await _fabrika.VBazataAsync(baza => baza.BundleItems
            .Where(red => red.BundleId == bandal.Id)
            .OrderBy(red => red.SortOrder)
            .Select(red => new { red.ProductId, red.DiscountPercent })
            .ToListAsync());

        Assert.Equal([(c.Id, 0), (b.Id, 25)], redove.Select(red =>
            (red.ProductId, red.DiscountPercent)));
    }

    /// <summary>
    /// Повторният идентичен запис не променя нищо (И10). Свидетелят е
    /// дневникът: той пише при всяка истинска промяна по бъндъла, а записът
    /// със същите стойности не бива да остави ред.
    /// </summary>
    [Fact]
    public async Task Povtorniyat_identichen_zapis_ne_pipa_bazata()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, _) = await TriProduktaAsync(klient, "bn8");

        var tyalo = BandalPomoshtnitsi.TyaloNaBandal(
            "Повторен bn8", osnovno: 10, sastav: [(a.Id, 5), (b.Id, 0)]);
        var bandal = await klient.SazdayBandalAsync(tyalo);

        async Task<(int Dnevnik, DateTimeOffset? Promenen)> SledaAsync() =>
            await _fabrika.VBazataAsync(async baza => (
                await baza.AuditLogs.CountAsync(red =>
                    red.EntityType == Bundle.AuditType
                    && red.EntityId == bandal.Id.ToString()),
                await baza.Bundles
                    .Where(red => red.Id == bandal.Id)
                    .Select(red => red.UpdatedAt)
                    .SingleAsync()));

        var predi = await SledaAsync();
        var povtoren = await klient.ZapishiAsync<BandalTyalo>(
            $"/api/bundles/{bandal.Id}", tyalo);

        BandalPomoshtnitsi.SashtiyatBandal(bandal, povtoren);
        Assert.Equal(predi, await SledaAsync());
    }

    // --- Отказите от част В --------------------------------------------------

    /// <summary>Границите, които валидаторът спира ПО ПОЛЕ, преди услугата.</summary>
    [Theory]
    [InlineData("prazno-zaglavie", "Title", "Напиши заглавие до 200 знака.")]
    [InlineData("dalgo-zaglavie", "Title", "Напиши заглавие до 200 знака.")]
    [InlineData("osnoven-procent", "PrimaryDiscountPercent", "Намалението е цяло число, процент от 0 до 100.")]
    [InlineData("procent-na-red", "Items[0].DiscountPercent", "Намалението е цяло число, процент от 0 до 100.")]
    [InlineData("dva-pati", "Items", "Един и същ продукт е посочен два пъти.")]
    [InlineData("edinadeset", "Items", "До 10 продукта в бъндъл.")]
    public async Task Otkaz_po_pole_predi_uslugata(string sluchay, string pole, string tekst)
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        // Пълният случай в представката: две съкратени еднакво се сблъскват
        // в адресите на категориите и дават 409 вместо проверявания отказ.
        var (a, b, _) = await TriProduktaAsync(klient, $"bn9-{sluchay}");

        object tyalo = sluchay switch
        {
            "prazno-zaglavie" => BandalPomoshtnitsi.TyaloNaBandal("  ", sastav: [(a.Id, 0)]),
            "dalgo-zaglavie" => BandalPomoshtnitsi.TyaloNaBandal(
                new string('я', 201), sastav: [(a.Id, 0)]),
            "osnoven-procent" => BandalPomoshtnitsi.TyaloNaBandal(
                "Процент", osnovno: 101, sastav: [(a.Id, 0)]),
            "procent-na-red" => BandalPomoshtnitsi.TyaloNaBandal(
                "Процент на ред", sastav: [(a.Id, -1)]),
            "dva-pati" => BandalPomoshtnitsi.TyaloNaBandal(
                "Дубъл", sastav: [(a.Id, 0), (b.Id, 0), (a.Id, 5)]),
            _ => new
            {
                title = "Единайсет",
                status = "Draft",
                primaryDiscountPercent = 0,
                allowCustomize = true,
                defaultChecked = true,
                hideOutOfStock = false,
                items = Enumerable.Range(0, 11)
                    .Select(_ => new { productId = Guid.CreateVersion7(), discountPercent = 0 })
                    .ToArray(),
            },
        };

        using var otgovor = await klient.PostAsJsonAsync("/api/bundles", tyalo);
        var problem = (await otgovor.ProblemAsync())!;

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var greshka = Assert.Single(problem.Errors!);

        Assert.Equal(pole, greshka.Key);
        Assert.Equal([tekst], greshka.Value);
    }

    [Fact]
    public async Task Publikuvane_bez_nito_edin_produkt_se_otkazva()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, _, _) = await TriProduktaAsync(klient, "bn10");

        // И при създаване, и при промяна на съществуваща чернова.
        using var sazdavane = await klient.PostAsJsonAsync(
            "/api/bundles", BandalPomoshtnitsi.TyaloNaBandal("Празен bn10", sastoyanie: "Published"));

        Assert.Equal(HttpStatusCode.BadRequest, sazdavane.StatusCode);

        var problem = (await sazdavane.ProblemAsync())!;

        Assert.Equal("bundle.empty", problem.Code);
        Assert.Equal("Публикуваният бъндъл трябва да има поне един продукт.", problem.Title);

        var chernova = await klient.SazdayBandalAsync(
            BandalPomoshtnitsi.TyaloNaBandal("Чернова bn10", sastav: [(a.Id, 0)]));

        using var promyana = await klient.PutAsJsonAsync(
            $"/api/bundles/{chernova.Id}",
            BandalPomoshtnitsi.TyaloNaBandal("Чернова bn10", sastoyanie: "Published"));

        Assert.Equal(HttpStatusCode.BadRequest, promyana.StatusCode);
        Assert.Equal("bundle.empty", (await promyana.ProblemAsync())?.Code);

        // Отказът не е пипнал нищо: съставът и състоянието са си същите.
        var sled = await klient.BandalAsync(chernova.Id);

        Assert.Equal("Draft", sled.Status);
        Assert.Equal([a.Id], sled.Items.Select(red => red.ProductId));
    }

    [Fact]
    public async Task Nepoznat_produkt_v_sastava_dava_400()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/bundles",
            BandalPomoshtnitsi.TyaloNaBandal(
                "Непознат bn11", sastav: [(Guid.CreateVersion7(), 0)]));
        var problem = (await otgovor.ProblemAsync())!;

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("bundle.items_invalid", problem.Code);
        Assert.Equal("Един от посочените продукти го няма.", problem.Title);
    }

    [Fact]
    public async Task Nepoznat_bandal_dava_404_na_trite_zayavki()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var niama = Guid.CreateVersion7();

        using var chetene = await klient.GetAsync($"/api/bundles/{niama}");
        using var zapis = await klient.PutAsJsonAsync(
            $"/api/bundles/{niama}", BandalPomoshtnitsi.TyaloNaBandal("Няма bn12"));
        using var triene = await klient.DeleteAsync($"/api/bundles/{niama}");

        foreach (var otgovor in new[] { chetene, zapis, triene })
        {
            Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
        }

        Assert.Equal("bundle.not_found", (await zapis.ProblemAsync())?.Code);
        Assert.Equal("Няма такъв бъндъл.", (await triene.ProblemAsync())?.Title);
    }

    /// <summary>
    /// Втората посока на правилото (Р219): в състава не влиза продукт, към
    /// чиято страница бъндълът вече е закачен.
    /// </summary>
    [Fact]
    public async Task Sastavat_ne_priema_produkt_kam_koyto_bandalat_e_zakachen()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, x) = await TriProduktaAsync(klient, "bn13");

        var bandal = await klient.SazdayBandalAsync(
            BandalPomoshtnitsi.TyaloNaBandal("Закачен bn13", sastav: [(a.Id, 0)]));

        await klient.ZakachiAsync(x.Id, bandal.Id);

        using var otgovor = await klient.PutAsJsonAsync(
            $"/api/bundles/{bandal.Id}",
            BandalPomoshtnitsi.TyaloNaBandal("Закачен bn13", sastav: [(a.Id, 0), (x.Id, 5)]));
        var problem = (await otgovor.ProblemAsync())!;

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("bundle.contains_product", problem.Code);
        Assert.Equal("Бъндълът не може да съдържа продукт, към който е закачен.", problem.Title);

        // Съставът е останал същият; продукт Б минава, щом не е закачен.
        Assert.Equal([a.Id], (await klient.BandalAsync(bandal.Id)).Items
            .Select(red => red.ProductId));

        var sB = await klient.ZapishiAsync<BandalTyalo>(
            $"/api/bundles/{bandal.Id}",
            BandalPomoshtnitsi.TyaloNaBandal("Закачен bn13", sastav: [(a.Id, 0), (b.Id, 5)]));

        Assert.Equal([a.Id, b.Id], sB.Items.Select(red => red.ProductId));
    }

    // --- Изтриването ----------------------------------------------------------

    [Fact]
    public async Task Iztrivaneto_chisti_sastava_i_zakachaniyata()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, c) = await TriProduktaAsync(klient, "bn14");

        var bandal = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "За триене bn14", sastav: [(a.Id, 0), (b.Id, 10)]));

        await klient.ZakachiAsync(c.Id, bandal.Id);

        using var triene = await klient.DeleteAsync($"/api/bundles/{bandal.Id}");

        Assert.Equal(HttpStatusCode.NoContent, triene.StatusCode);

        var ostanalo = await _fabrika.VBazataAsync(async baza => (
            await baza.Bundles.CountAsync(red => red.Id == bandal.Id),
            await baza.BundleItems.CountAsync(red => red.BundleId == bandal.Id),
            await baza.ProductBundles.CountAsync(red => red.BundleId == bandal.Id)));

        Assert.Equal((0, 0, 0), ostanalo);

        // Продуктите са си там; табът на В е празен, не счупен.
        Assert.Empty(await klient.ZakacheniteAsync(c.Id));
        Assert.Equal(a.Name, (await klient.ProchetiProduktaAsync(a.Id)).Name);
    }

    // --- Одитът ----------------------------------------------------------------

    /// <summary>
    /// Както при купоните: създаване, промяна и изтриване оставят ред в
    /// дневника, а състоянието в него е НИЗ (поуката от Д16).
    /// </summary>
    [Fact]
    public async Task Dnevnikat_pishe_trite_deystviya_sas_sastoyanieto_kato_niz()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, _, _) = await TriProduktaAsync(klient, "bn15");

        var bandal = await klient.SazdayBandalAsync(
            BandalPomoshtnitsi.TyaloNaBandal("Одит bn15", sastav: [(a.Id, 0)]));

        await klient.ZapishiAsync<BandalTyalo>(
            $"/api/bundles/{bandal.Id}",
            BandalPomoshtnitsi.TyaloNaBandal(
                "Одит bn15", sastoyanie: "Published", sastav: [(a.Id, 0)]));

        using var triene = await klient.DeleteAsync($"/api/bundles/{bandal.Id}");

        triene.EnsureSuccessStatusCode();

        var redove = await _fabrika.VBazataAsync(baza => baza.AuditLogs
            .Where(red => red.EntityType == Bundle.AuditType
                && red.EntityId == bandal.Id.ToString())
            .OrderBy(red => red.OccurredAt)
            .Select(red => new { red.Action, red.Changes })
            .ToListAsync());

        Assert.Equal(
            ["bundle.created", "bundle.updated", "bundle.deleted"],
            redove.Select(red => red.Action));

        // „Draft“ и „Published“ като думи, не 0 и 1.
        Assert.Contains("\"Draft\"", redove[0].Changes);
        Assert.Contains("\"Published\"", redove[1].Changes);
        Assert.DoesNotContain("\"Status\":{\"predi\":0", redove[1].Changes);
    }

    // --- Ролите ------------------------------------------------------------------

    [Fact]
    public async Task Redaktorat_chete_a_pisaneto_mu_e_zabraneno()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, _, _) = await TriProduktaAsync(admin, "bn16");

        var bandal = await admin.SazdayBandalAsync(
            BandalPomoshtnitsi.TyaloNaBandal("Роли bn16", sastav: [(a.Id, 0)]));

        var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);
        var bezVhod = await _fabrika.KlientAsync();

        // Трите четения минават.
        Assert.NotNull(await redaktor.GetFromJsonAsync<BandalSpisakTyalo>("/api/bundles"));
        Assert.NotNull(await redaktor.GetFromJsonAsync<BandalTyalo[]>("/api/bundles/all"));
        Assert.Equal(bandal.Id, (await redaktor.BandalAsync(bandal.Id)).Id);

        // Писането е 403, без вход — 401.
        using var sazdavane = await redaktor.PostAsJsonAsync(
            "/api/bundles", BandalPomoshtnitsi.TyaloNaBandal("Опит bn16"));
        using var promyana = await redaktor.PutAsJsonAsync(
            $"/api/bundles/{bandal.Id}",
            BandalPomoshtnitsi.TyaloNaBandal("Опит bn16", sastav: [(a.Id, 0)]));
        using var triene = await redaktor.DeleteAsync($"/api/bundles/{bandal.Id}");
        using var anonimno = await bezVhod.GetAsync("/api/bundles");

        Assert.Equal(HttpStatusCode.Forbidden, sazdavane.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, promyana.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, triene.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonimno.StatusCode);

        // Нищо от опитите не е минало.
        Assert.Equal("Роли bn16", (await admin.BandalAsync(bandal.Id)).Title);
    }

    // --- Помощници ------------------------------------------------------------

    private static async Task<(ProduktDetailTyalo A, ProduktDetailTyalo B, ProduktDetailTyalo C)>
        TriProduktaAsync(HttpClient klient, string prefiks)
    {
        var osnova = await klient.OsnovaAsync(prefiks);

        return (
            await klient.ProduktAsync(osnova, $"А {prefiks}", $"{prefiks}-a"),
            await klient.ProduktAsync(osnova, $"Б {prefiks}", $"{prefiks}-b"),
            await klient.ProduktAsync(osnova, $"В {prefiks}", $"{prefiks}-c"));
    }
}
