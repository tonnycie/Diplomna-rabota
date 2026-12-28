using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Табът „Често купувани“ (Р218–Р220): `GET` и `PUT
/// /api/products/{id}/bundles`, и животът на закачанията при кошче,
/// възстановяване, дублиране и окончателно изтриване на продукт.
///
/// Предметът пак е базата (И10): редът е редът на закачане, разкачането не
/// трие бъндъла, а изтритият продукт не оставя осиротели редове и връща
/// изпразнения публикуван бъндъл в чернова.
/// </summary>
[Collection(ApiCollection.Ime)]
public class ProductBundlesTests
{
    private readonly PeroApiFactory _fabrika;

    public ProductBundlesTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Закачане, ред, разкачане -------------------------------------------

    [Fact]
    public async Task Zakachane_chete_se_v_reda_na_zakachane_s_podrobnite_zapisi()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (x, a, b) = await TriProduktaAsync(klient, "pb1");
        var (parvi, vtori) = await DvaBandalaAsync(klient, "pb1", a.Id, b.Id);

        var zapisani = await klient.ZakachiAsync(x.Id, vtori.Id, parvi.Id);

        // Редът е редът на ид-тата в заявката, не на създаването.
        Assert.Equal([vtori.Id, parvi.Id], zapisani.Select(red => red.Id));

        var procheteni = await klient.ZakacheniteAsync(x.Id);

        Assert.Equal([vtori.Id, parvi.Id], procheteni.Select(red => red.Id));

        // Всеки е подробният запис: табът показва и продуктите, и настройките.
        Assert.Equal([a.Id], procheteni[1].Items.Select(red => red.ProductId));
        Assert.Equal(ProduktPomoshtnitsi.Cena, procheteni[1].Items[0].RegularPrice);

        // И в базата редът е по SortOrder.
        var redove = await _fabrika.VBazataAsync(baza => baza.ProductBundles
            .Where(red => red.ProductId == x.Id)
            .OrderBy(red => red.SortOrder)
            .Select(red => red.BundleId)
            .ToListAsync());

        Assert.Equal([vtori.Id, parvi.Id], redove);
    }

    [Fact]
    public async Task Razmestvane_i_razkachane_ne_triyat_bandala()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (x, a, b) = await TriProduktaAsync(klient, "pb2");
        var (parvi, vtori) = await DvaBandalaAsync(klient, "pb2", a.Id, b.Id);

        await klient.ZakachiAsync(x.Id, parvi.Id, vtori.Id);

        // Разместване: същите два, обърнати.
        var razmesteni = await klient.ZakachiAsync(x.Id, vtori.Id, parvi.Id);

        Assert.Equal([vtori.Id, parvi.Id], razmesteni.Select(red => red.Id));

        // „Махни“ разкача, без да трие бъндъла от мениджъра.
        var ostanal = await klient.ZakachiAsync(x.Id, vtori.Id);

        Assert.Equal([vtori.Id], ostanal.Select(red => red.Id));
        Assert.Equal(parvi.Title, (await klient.BandalAsync(parvi.Id)).Title);

        // Празният списък разкача всичко.
        Assert.Empty(await klient.ZakachiAsync(x.Id));
        Assert.Equal(0, await _fabrika.VBazataAsync(baza => baza.ProductBundles
            .CountAsync(red => red.ProductId == x.Id)));
    }

    // --- Отказите -------------------------------------------------------------

    /// <summary>
    /// Първата посока на правилото (Р219): бъндъл, който СЪДЪРЖА продукта, не
    /// се закача към него. Обратната пази `BundlesTests`.
    /// </summary>
    [Fact]
    public async Task Bandal_sas_samiya_produkt_ne_se_zakachva()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (x, a, _) = await TriProduktaAsync(klient, "pb3");

        var sasX = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "Съдържа X pb3", sastav: [(a.Id, 0), (x.Id, 5)]));

        using var otgovor = await klient.PutAsJsonAsync(
            $"/api/products/{x.Id}/bundles", new { bundleIds = new[] { sasX.Id } });
        var problem = (await otgovor.ProblemAsync())!;

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("bundle.contains_product", problem.Code);
        Assert.Equal("Бъндълът съдържа самия продукт.", problem.Title);
        Assert.Empty(await klient.ZakacheniteAsync(x.Id));
    }

    /// <summary>
    /// Непознато ид в тялото е 400, не 404: ресурсът на адреса (продуктът) си
    /// е на мястото — както „media.not_found“ при галерията.
    /// </summary>
    [Fact]
    public async Task Nepoznato_id_v_spisaka_dava_400()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (x, a, _) = await TriProduktaAsync(klient, "pb4");
        var (parvi, _) = await DvaBandalaAsync(klient, "pb4", a.Id, a.Id);

        await klient.ZakachiAsync(x.Id, parvi.Id);

        using var otgovor = await klient.PutAsJsonAsync(
            $"/api/products/{x.Id}/bundles",
            new { bundleIds = new[] { parvi.Id, Guid.CreateVersion7() } });
        var problem = (await otgovor.ProblemAsync())!;

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("bundle.not_found", problem.Code);
        Assert.Equal("Един от посочените бъндъли го няма.", problem.Title);

        // Половин заявка не е минала: закаченото е каквото беше.
        Assert.Equal([parvi.Id], (await klient.ZakacheniteAsync(x.Id)).Select(red => red.Id));
    }

    [Fact]
    public async Task Edno_id_dva_pati_se_otkazva_ot_validatora()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (x, a, _) = await TriProduktaAsync(klient, "pb5");
        var (parvi, _) = await DvaBandalaAsync(klient, "pb5", a.Id, a.Id);

        using var otgovor = await klient.PutAsJsonAsync(
            $"/api/products/{x.Id}/bundles",
            new { bundleIds = new[] { parvi.Id, parvi.Id } });
        var problem = (await otgovor.ProblemAsync())!;

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var greshka = Assert.Single(problem.Errors!);

        Assert.Equal("BundleIds", greshka.Key);
        Assert.Equal(["Един и същ бъндъл е посочен два пъти."], greshka.Value);
    }

    [Fact]
    public async Task Nepoznat_produkt_dava_404()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var pat = $"/api/products/{Guid.CreateVersion7()}/bundles";

        using var chetene = await klient.GetAsync(pat);
        using var zapis = await klient.PutAsJsonAsync(pat, new { bundleIds = Array.Empty<Guid>() });

        Assert.Equal(HttpStatusCode.NotFound, chetene.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, zapis.StatusCode);
        Assert.Equal("product.not_found", (await zapis.ProblemAsync())?.Code);
    }

    // --- Животът на продукта ----------------------------------------------------

    /// <summary>
    /// Окончателното изтриване чисти и състава, и закачанията, а публикуван
    /// бъндъл, останал без нито един продукт, става чернова (Р219) — в
    /// същата транзакция.
    /// </summary>
    [Fact]
    public async Task Iztrivaneto_na_produkt_chisti_i_vrashta_izprazneniya_v_chernova()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (x, a, b) = await TriProduktaAsync(klient, "pb6");

        // X е единственият продукт на публикувания; и ред в по-голям бъндъл.
        var samoX = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "Само X pb6", sastoyanie: "Published", sastav: [(x.Id, 10)]));
        var golyam = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "Голям pb6", sastoyanie: "Published", sastav: [(a.Id, 0), (x.Id, 0)]));

        // X показва и бъндъл на страницата си — ЧУЖД, защото своя (с него
        // вътре) правилото Р219 не дава да се закачи.
        var chuzhd = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "Чужд pb6", sastav: [(a.Id, 0)]));

        await klient.ZakachiAsync(x.Id, chuzhd.Id);
        await klient.ZakachiAsync(b.Id, samoX.Id);

        await klient.PremestiVKoshchetoAsync(x.Id);

        using var iztrivane = await klient.DeleteAsync($"/api/products/{x.Id}");

        iztrivane.EnsureSuccessStatusCode();

        var sled = await _fabrika.VBazataAsync(async baza => (
            Sastav: await baza.BundleItems.CountAsync(red => red.ProductId == x.Id),
            Zakachaniya: await baza.ProductBundles.CountAsync(red => red.ProductId == x.Id),
            SamoX: await baza.Bundles.Where(red => red.Id == samoX.Id)
                .Select(red => red.Status).SingleAsync(),
            Golyam: await baza.Bundles.Where(red => red.Id == golyam.Id)
                .Select(red => red.Status).SingleAsync()));

        // Нито осиротял ред, нито публикувано „предложение“ без продукти.
        Assert.Equal(0, sled.Sastav);
        Assert.Equal(0, sled.Zakachaniya);
        Assert.Equal("Draft", sled.SamoX);
        Assert.Equal("Published", sled.Golyam);

        // Изпразненият остава закачен при Б, като чернова: табът го показва,
        // магазинът (в следващата задача) няма да го покаже.
        Assert.Equal([samoX.Id], (await klient.ZakacheniteAsync(b.Id)).Select(red => red.Id));
        Assert.Empty((await klient.BandalAsync(samoX.Id)).Items);
    }

    /// <summary>
    /// Дублирането пренася закачанията и НЕ пипа съставите (Р219): копието
    /// предлага същите бъндъли, но не влиза в ничий състав.
    /// </summary>
    [Fact]
    public async Task Dubliraneto_prenasya_zakachaniyata_i_ne_pipa_sastavite()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("pb7");
        var x = await klient.ProduktAsync(osnova, "Оригинал pb7", "pb7-original");
        var a = await klient.ProduktAsync(osnova, "А pb7", "pb7-a");

        var (parvi, vtori) = await DvaBandalaAsync(klient, "pb7", a.Id, a.Id);
        var sasX = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "Съставът му pb7", sastav: [(x.Id, 15)]));

        await klient.ZakachiAsync(x.Id, vtori.Id, parvi.Id);

        var kopie = await klient.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(osnova, "Копие pb7", "pb7-kopie", kopieOt: x.Id));

        // Копието показва същите бъндъли, в същия ред.
        Assert.Equal(
            [vtori.Id, parvi.Id],
            (await klient.ZakacheniteAsync(kopie.Id)).Select(red => red.Id));

        // Но не е влязло в състава на „Съставът му“ — там е само оригиналът.
        Assert.Equal([x.Id], (await klient.BandalAsync(sasX.Id)).Items
            .Select(red => red.ProductId));

        // Оригиналът е непокътнат.
        Assert.Equal(
            [vtori.Id, parvi.Id],
            (await klient.ZakacheniteAsync(x.Id)).Select(red => red.Id));
    }

    [Fact]
    public async Task Koshcheto_i_vrashtaneto_ne_gubyat_nishto()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (x, a, _) = await TriProduktaAsync(klient, "pb8");

        var bandal = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            "С X pb8", sastav: [(a.Id, 0), (x.Id, 20)]));
        var (parvi, _) = await DvaBandalaAsync(klient, "pb8", a.Id, a.Id);

        await klient.ZakachiAsync(x.Id, parvi.Id);
        await klient.PremestiVKoshchetoAsync(x.Id);

        // В кошчето нищо не се губи: съставът и закачанията са си там.
        var vKoshcheto = await _fabrika.VBazataAsync(async baza => (
            await baza.BundleItems.CountAsync(red => red.ProductId == x.Id),
            await baza.ProductBundles.CountAsync(red => red.ProductId == x.Id)));

        Assert.Equal((1, 1), vKoshcheto);

        using var vrashtane = await klient.PostAsync($"/api/products/{x.Id}/restore", null);

        vrashtane.EnsureSuccessStatusCode();

        Assert.Equal([parvi.Id], (await klient.ZakacheniteAsync(x.Id)).Select(red => red.Id));
        Assert.Equal(
            [a.Id, x.Id],
            (await klient.BandalAsync(bandal.Id)).Items.Select(red => red.ProductId));
    }

    // --- Ролите --------------------------------------------------------------------

    [Fact]
    public async Task Redaktorat_chete_taba_no_ne_pishe()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (x, a, _) = await TriProduktaAsync(admin, "pb9");
        var (parvi, _) = await DvaBandalaAsync(admin, "pb9", a.Id, a.Id);

        await admin.ZakachiAsync(x.Id, parvi.Id);

        var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);

        Assert.Equal(
            [parvi.Id],
            (await redaktor.ZakacheniteAsync(x.Id)).Select(red => red.Id));

        using var zapis = await redaktor.PutAsJsonAsync(
            $"/api/products/{x.Id}/bundles", new { bundleIds = Array.Empty<Guid>() });

        Assert.Equal(HttpStatusCode.Forbidden, zapis.StatusCode);
        Assert.Equal([parvi.Id], (await admin.ZakacheniteAsync(x.Id)).Select(red => red.Id));
    }

    // --- Помощници --------------------------------------------------------------

    private static async Task<(ProduktDetailTyalo X, ProduktDetailTyalo A, ProduktDetailTyalo B)>
        TriProduktaAsync(HttpClient klient, string prefiks)
    {
        var osnova = await klient.OsnovaAsync(prefiks);

        return (
            await klient.ProduktAsync(osnova, $"Х {prefiks}", $"{prefiks}-x"),
            await klient.ProduktAsync(osnova, $"А {prefiks}", $"{prefiks}-a"),
            await klient.ProduktAsync(osnova, $"Б {prefiks}", $"{prefiks}-b"));
    }

    private static async Task<(BandalTyalo Parvi, BandalTyalo Vtori)> DvaBandalaAsync(
        HttpClient klient, string prefiks, Guid parviProdukt, Guid vtoriProdukt)
    {
        var parvi = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            $"Първи {prefiks}", sastav: [(parviProdukt, 0)]));
        var vtori = await klient.SazdayBandalAsync(BandalPomoshtnitsi.TyaloNaBandal(
            $"Втори {prefiks}", sastav: [(vtoriProdukt, 10)]));

        return (parvi, vtori);
    }
}
