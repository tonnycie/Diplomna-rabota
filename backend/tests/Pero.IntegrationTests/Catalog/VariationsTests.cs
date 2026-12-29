using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Catalog;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Групите вариации (Р221, Р222): `GET` и `PUT /api/products/{id}/variations`.
///
/// Предметът е БАЗАТА: групата е симетрична и с общ ред, продукт членува в
/// най-много една група, група с един член се разпуска, и нищо не осиротява
/// при махане, напускане, триене, кошче и дублиране.
/// </summary>
[Collection(ApiCollection.Ime)]
public class VariationsTests
{
    private readonly PeroApiFactory _fabrika;

    public VariationsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Четенето -----------------------------------------------------------

    /// <summary>Продукт без група връща само себе си: табът има какво да покаже.</summary>
    [Fact]
    public async Task Bez_grupa_spisakat_e_samo_toy()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (moyat, _, _) = await TriAsync(klient, "vg1");

        var spisak = await ChlenoveAsync(klient, moyat.Id);

        var edinstven = Assert.Single(spisak.Members);

        Assert.Equal((moyat.Id, 0), (edinstven.Id, edinstven.SortOrder));
        Assert.False((await klient.ProchetiProduktaAsync(moyat.Id)).HasVariations);
    }

    // --- Симетрията (И3) ------------------------------------------------------

    /// <summary>
    /// Закачиш ли бялата писалка към черната, бялата показва черната без
    /// втори запис, и редът е един и същ отвсякъде.
    /// </summary>
    [Fact]
    public async Task Grupata_e_simetrichna_s_obsht_red()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, c) = await TriAsync(klient, "vg2");

        // Групата се създава от страницата на А.
        var zapisani = await ZapishiAsync(klient, a.Id, [a.Id, b.Id]);

        Assert.Equal([a.Id, b.Id], zapisani.Members.Select(red => red.Id));

        // Б я вижда СЪЩАТА, без втори запис (И3).
        var otB = await ChlenoveAsync(klient, b.Id);

        Assert.Equal([a.Id, b.Id], otB.Members.Select(red => red.Id));
        Assert.Equal([0, 1], otB.Members.Select(red => red.SortOrder));
        Assert.True((await klient.ProchetiProduktaAsync(b.Id)).HasVariations);

        // Третият се добавя от страницата на Б; видимо е и от В.
        await ZapishiAsync(klient, b.Id, [a.Id, b.Id, c.Id]);

        Assert.Equal(
            [a.Id, b.Id, c.Id],
            (await ChlenoveAsync(klient, c.Id)).Members.Select(red => red.Id));

        // Разместване от страницата на В — редът е НА ГРУПАТА и се вижда отвсякъде.
        await ZapishiAsync(klient, c.Id, [c.Id, a.Id, b.Id]);

        foreach (var produkt in new[] { a.Id, b.Id, c.Id })
        {
            var negov = await ChlenoveAsync(klient, produkt);

            Assert.Equal([c.Id, a.Id, b.Id], negov.Members.Select(red => red.Id));
            Assert.Equal([0, 1, 2], negov.Members.Select(red => red.SortOrder));
        }

        // Една група в базата, с три члена.
        Assert.Equal(1, await BroyGrupiAsync(a.Id, b.Id, c.Id));
    }

    /// <summary>Елементът носи каквото редът в таба показва.</summary>
    [Fact]
    public async Task Elementat_nosi_danni_za_reda_v_taba()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, _) = await TriAsync(klient, "vg3");

        var zapisani = await ZapishiAsync(klient, a.Id, [a.Id, b.Id]);
        var drugiyat = zapisani.Members.Single(red => red.Id == b.Id);

        Assert.Equal(
            (b.Name, b.Slug, "Draft", b.BrandName),
            (drugiyat.Name, drugiyat.Slug, drugiyat.Status, drugiyat.BrandName));
    }

    // --- Махане, напускане, разпускане ---------------------------------------

    /// <summary>
    /// „Махни“ на член: изпадналият остава БЕЗ група, редът на останалите се
    /// сгъстява. Напускане от група с трима оставя другите двама свързани.
    /// </summary>
    [Fact]
    public async Task Mahane_i_napuskane_ostavyat_grupata_vyarna()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, c) = await TriAsync(klient, "vg4");

        await ZapishiAsync(klient, a.Id, [a.Id, b.Id, c.Id]);

        // „Махни“ върху Б, от страницата на А.
        await ZapishiAsync(klient, a.Id, [a.Id, c.Id]);

        var naB = await ChlenoveAsync(klient, b.Id);

        Assert.Equal([b.Id], naB.Members.Select(red => red.Id));
        Assert.False((await klient.ProchetiProduktaAsync(b.Id)).HasVariations);
        Assert.Equal(
            [0, 1],
            (await ChlenoveAsync(klient, a.Id)).Members.Select(red => red.SortOrder));

        // Напускане със „само себе си“ от група с ДВАМА: останалият сам не е
        // група — тя се разпуска, а не остава „група от един“ (Р222).
        await ZapishiAsync(klient, a.Id, [a.Id]);

        Assert.Equal(0, await BroyGrupiAsync(a.Id, b.Id, c.Id));
        Assert.Equal(0, await BroyChlenstvaAsync(a.Id, b.Id, c.Id));
    }

    /// <summary>Напускане от група с трима: другите остават свързани помежду си.</summary>
    [Fact]
    public async Task Napuskane_ot_golyama_grupa_pazi_ostanalite()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, c) = await TriAsync(klient, "vg5");

        await ZapishiAsync(klient, a.Id, [a.Id, b.Id, c.Id]);
        await ZapishiAsync(klient, b.Id, [b.Id]);

        Assert.Equal([b.Id], (await ChlenoveAsync(klient, b.Id)).Members.Select(red => red.Id));

        var ostanali = await ChlenoveAsync(klient, a.Id);

        Assert.Equal([a.Id, c.Id], ostanali.Members.Select(red => red.Id));
        Assert.Equal([0, 1], ostanali.Members.Select(red => red.SortOrder));
    }

    /// <summary>Напускане без група изобщо не пише: няма нова група от един.</summary>
    [Fact]
    public async Task Napuskane_bez_grupa_e_prazen_zapis()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (moyat, _, _) = await TriAsync(klient, "vg6");

        var spisak = await ZapishiAsync(klient, moyat.Id, [moyat.Id]);

        Assert.Equal([moyat.Id], spisak.Members.Select(red => red.Id));
        Assert.Equal(0, await BroyGrupiAsync(moyat.Id));
    }

    // --- Разликовият запис ----------------------------------------------------

    /// <summary>
    /// Повторният идентичен `PUT` не пренаписва: същата група, същите
    /// редове, същият ред — не изтрита и създадена наново.
    /// </summary>
    [Fact]
    public async Task Povtorniyat_identichen_zapis_ne_promenya_nishto()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, c) = await TriAsync(klient, "vg7");

        await ZapishiAsync(klient, a.Id, [b.Id, a.Id, c.Id]);

        var predi = await RedoveAsync(a.Id, b.Id, c.Id);

        await ZapishiAsync(klient, a.Id, [b.Id, a.Id, c.Id]);

        var sled = await RedoveAsync(a.Id, b.Id, c.Id);

        // Същото ид на групата доказва, че нищо не е изтрито и създадено
        // наново; същите редове — че разликовият запис не е пипнал базата.
        Assert.Equal(predi, sled);
    }

    // --- Отказите (част В) ------------------------------------------------------

    [Theory]
    [InlineData("bez-sebe-si", "product.variations_invalid", "Списъкът трябва да съдържа и самия продукт.")]
    [InlineData("nepoznat", "product.variations_invalid", "Един от посочените продукти го няма.")]
    [InlineData("prazen", null, "Списъкът е празен.")]
    [InlineData("dva-pati", null, "Един и същ продукт е посочен два пъти.")]
    [InlineData("nad-tavana", null, "До 20 продукта в група вариации.")]
    [InlineData("prazno-id", null, "Празно ид в списъка.")]
    public async Task Otkaz_ne_pipa_zapisanoto(string sluchay, string? kod, string tekst)
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (moyat, a, b) = await TriAsync(klient, $"vg8-{sluchay}");

        await ZapishiAsync(klient, moyat.Id, [moyat.Id, a.Id]);

        Guid[] greshen = sluchay switch
        {
            "bez-sebe-si" => [a.Id, b.Id],
            "nepoznat" => [moyat.Id, Guid.CreateVersion7()],
            "prazen" => [],
            "dva-pati" => [moyat.Id, a.Id, a.Id],
            "nad-tavana" => [moyat.Id, .. Enumerable.Range(0, 20).Select(_ => Guid.CreateVersion7())],
            _ => [moyat.Id, Guid.Empty],
        };

        using var otgovor = await klient.PutAsJsonAsync(Pat(moyat.Id), new { memberIds = greshen });
        var problem = (await otgovor.ProblemAsync())!;

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        if (kod is not null)
        {
            Assert.Equal((kod, tekst), (problem.Code, problem.Title));
        }
        else
        {
            var greshka = Assert.Single(problem.Errors!);

            Assert.StartsWith("MemberIds", greshka.Key, StringComparison.Ordinal);
            Assert.Equal([tekst], greshka.Value);
        }

        // Записаното е същото: половин приет списък е по-лош от отказан.
        Assert.Equal(
            [moyat.Id, a.Id],
            (await ChlenoveAsync(klient, moyat.Id)).Members.Select(red => red.Id));
    }

    /// <summary>
    /// Продукт от ДРУГА група е отказ с името му (И7), не тихо сливане — и
    /// двете групи остават каквито са били.
    /// </summary>
    [Fact]
    public async Task Produkt_ot_druga_grupa_e_otkaz_s_imeto()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, _) = await TriAsync(klient, "vg9");
        var osnova = await klient.OsnovaAsync("vg9b");
        var c = await RazcvetkaAsync(klient, osnova, "Чуждият vg9b", "vg9b-chuzhd");
        var d = await RazcvetkaAsync(klient, osnova, "Г vg9b", "vg9b-d");

        await ZapishiAsync(klient, a.Id, [a.Id, b.Id]);
        await ZapishiAsync(klient, c.Id, [c.Id, d.Id]);

        using var otgovor = await klient.PutAsJsonAsync(
            Pat(a.Id), new { memberIds = new[] { a.Id, b.Id, c.Id } });
        var problem = (await otgovor.ProblemAsync())!;

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("product.variations_conflict", problem.Code);
        Assert.Equal(
            "„Чуждият vg9b“ вече е във вариации на друг продукт. Първо го махни оттам.",
            problem.Title);

        // Нито една от двете групи не е пипната.
        Assert.Equal(
            [a.Id, b.Id],
            (await ChlenoveAsync(klient, a.Id)).Members.Select(red => red.Id));
        Assert.Equal(
            [c.Id, d.Id],
            (await ChlenoveAsync(klient, c.Id)).Members.Select(red => red.Id));
    }

    /// <summary>
    /// „Един продукт — една група“ го пази САМАТА БАЗА (Р222): втори ред за
    /// същия продукт пада на уникалния индекс, не на проверка в услугата —
    /// затова и двете едновременни заявки не могат да минат.
    /// </summary>
    [Fact]
    public async Task Bazata_ne_puska_produkt_v_dve_grupi()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, c) = await TriAsync(klient, "vg10");

        await ZapishiAsync(klient, a.Id, [a.Id, b.Id]);

        await Assert.ThrowsAsync<DbUpdateException>(() => _fabrika.VBazataAsync(async baza =>
        {
            var chuzhda = new VariantGroup { Id = Guid.CreateVersion7() };

            baza.VariantGroups.Add(chuzhda);
            baza.VariantGroupMembers.Add(new VariantGroupMember
            {
                VariantGroupId = chuzhda.Id,
                ProductId = a.Id,
                SortOrder = 0,
            });
            baza.VariantGroupMembers.Add(new VariantGroupMember
            {
                VariantGroupId = chuzhda.Id,
                ProductId = c.Id,
                SortOrder = 1,
            });

            return await baza.SaveChangesAsync();
        }));
    }

    [Fact]
    public async Task Nepoznat_produkt_dava_404()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var id = Guid.CreateVersion7();
        var pat = Pat(id);

        using var chetene = await klient.GetAsync(pat);

        // Списъкът е валиден по форма, за да стигне до услугата: 404 е за
        // адреса, не за тялото.
        using var zapis = await klient.PutAsJsonAsync(pat, new { memberIds = new[] { id } });

        Assert.Equal(HttpStatusCode.NotFound, chetene.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, zapis.StatusCode);
        Assert.Equal("product.not_found", (await zapis.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Redaktorat_chete_no_ne_pishe()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (moyat, a, _) = await TriAsync(admin, "vg11");

        await ZapishiAsync(admin, moyat.Id, [moyat.Id, a.Id]);

        var redaktor = await _fabrika.KatoAsync(PeroApiFactory.RedaktorImeyl);
        var neznaen = await _fabrika.KlientAsync();

        Assert.Equal(
            [moyat.Id, a.Id],
            (await ChlenoveAsync(redaktor, moyat.Id)).Members.Select(red => red.Id));

        using var otRedaktora = await redaktor.PutAsJsonAsync(
            Pat(moyat.Id), new { memberIds = new[] { moyat.Id } });
        using var bezVhod = await neznaen.GetAsync(Pat(moyat.Id));

        Assert.Equal(HttpStatusCode.Forbidden, otRedaktora.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, bezVhod.StatusCode);
        Assert.Equal(2, await BroyChlenstvaAsync(moyat.Id, a.Id));
    }

    // --- Животът на продукта ----------------------------------------------------

    /// <summary>
    /// Окончателното изтриване маха членството (каскадата), а групата от
    /// двама се разпуска в същата транзакция (Р222).
    /// </summary>
    [Fact]
    public async Task Iztrivaneto_maha_chlenstvoto_i_razpuska_grupata_ot_dvama()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, c) = await TriAsync(klient, "vg12");

        await ZapishiAsync(klient, a.Id, [a.Id, b.Id, c.Id]);

        // Трима минус изтрития: групата остава жива, редът се сгъстява.
        await klient.PremestiVKoshchetoAsync(a.Id);

        using var parvo = await klient.DeleteAsync($"/api/products/{a.Id}");

        parvo.EnsureSuccessStatusCode();

        var ostanali = await ChlenoveAsync(klient, b.Id);

        Assert.Equal([b.Id, c.Id], ostanali.Members.Select(red => red.Id));
        Assert.Equal([0, 1], ostanali.Members.Select(red => red.SortOrder));

        // Двама минус изтрития: групата се разпуска, останалият е без група.
        await klient.PremestiVKoshchetoAsync(b.Id);

        using var vtoro = await klient.DeleteAsync($"/api/products/{b.Id}");

        vtoro.EnsureSuccessStatusCode();

        Assert.Equal([c.Id], (await ChlenoveAsync(klient, c.Id)).Members.Select(red => red.Id));
        Assert.Equal(0, await BroyGrupiAsync(c.Id));
        Assert.Equal(0, await BroyChlenstvaAsync(a.Id, b.Id, c.Id));
    }

    /// <summary>
    /// Кошчето и възстановяването НЕ пипат членството (Р222): магазинът
    /// просто не показва непубликувания член.
    /// </summary>
    [Fact]
    public async Task Koshcheto_i_vrashtaneto_pazyat_chlenstvoto()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var (a, b, _) = await TriAsync(klient, "vg13");

        await ZapishiAsync(klient, a.Id, [a.Id, b.Id]);
        await klient.PremestiVKoshchetoAsync(a.Id);

        // В кошчето А още е член и табът на Б го показва с реда му.
        var otB = await ChlenoveAsync(klient, b.Id);

        Assert.Equal("Trashed", otB.Members.Single(red => red.Id == a.Id).Status);

        using var vrashtane = await klient.PostAsync($"/api/products/{a.Id}/restore", null);

        vrashtane.EnsureSuccessStatusCode();

        Assert.Equal(
            [a.Id, b.Id],
            (await ChlenoveAsync(klient, a.Id)).Members.Select(red => red.Id));
        Assert.Equal(2, await BroyChlenstvaAsync(a.Id, b.Id));
    }

    /// <summary>
    /// Дублирането НЕ пренася членството (Р222): копието е нов продукт, не
    /// нова разцветка — групата остава каквато е била.
    /// </summary>
    [Fact]
    public async Task Kopieto_izliza_bez_grupa()
    {
        var klient = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var osnova = await klient.OsnovaAsync("vg14");
        var a = await RazcvetkaAsync(klient, osnova, "Оригинал vg14", "vg14-original");
        var b = await RazcvetkaAsync(klient, osnova, "Б vg14", "vg14-b");

        await ZapishiAsync(klient, a.Id, [a.Id, b.Id]);

        var kopie = await klient.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(
                osnova, "Копие vg14", "vg14-kopie", kopieOt: a.Id,
                kratko: "Разцветка от същия модел, за групата."));

        Assert.False(kopie.HasVariations);
        Assert.Equal(
            [kopie.Id],
            (await ChlenoveAsync(klient, kopie.Id)).Members.Select(red => red.Id));
        Assert.Equal(
            [a.Id, b.Id],
            (await ChlenoveAsync(klient, a.Id)).Members.Select(red => red.Id));
        Assert.Equal(2, await BroyChlenstvaAsync(a.Id, b.Id, kopie.Id));
    }

    // --- Помощници ----------------------------------------------------------

    private static string Pat(Guid produkt) => $"/api/products/{produkt}/variations";

    /// <summary>
    /// Без „Писалка“ в краткото описание: тези тестове правят десетки
    /// продукти и иначе избутват сцената на търсенето от първата страница.
    /// </summary>
    internal static Task<ProduktDetailTyalo> RazcvetkaAsync(
        HttpClient klient,
        ProduktOsnova osnova,
        string ime,
        string slug,
        string? sku = null) =>
        klient.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(
                osnova, ime, slug, sku, kratko: "Разцветка от същия модел, за групата."));

    private static async Task<(ProduktDetailTyalo A, ProduktDetailTyalo B, ProduktDetailTyalo C)>
        TriAsync(HttpClient klient, string prefiks)
    {
        var osnova = await klient.OsnovaAsync(prefiks);

        return (
            await RazcvetkaAsync(klient, osnova, $"А {prefiks}", $"{prefiks}-a"),
            await RazcvetkaAsync(klient, osnova, $"Б {prefiks}", $"{prefiks}-b"),
            await RazcvetkaAsync(klient, osnova, $"В {prefiks}", $"{prefiks}-c"));
    }

    private static Task<VariaciiTyalo> ZapishiAsync(
        HttpClient klient, Guid produkt, Guid[] memberIds) =>
        klient.ZapishiAsync<VariaciiTyalo>(Pat(produkt), new { memberIds });

    private static async Task<VariaciiTyalo> ChlenoveAsync(HttpClient klient, Guid produkt) =>
        (await klient.GetFromJsonAsync<VariaciiTyalo>(Pat(produkt)))!;

    private Task<int> BroyGrupiAsync(params Guid[] produkti) => _fabrika.VBazataAsync(baza =>
        baza.VariantGroups.CountAsync(grupa =>
            grupa.Members.Any(chlen => produkti.Contains(chlen.ProductId))));

    private Task<int> BroyChlenstvaAsync(params Guid[] produkti) => _fabrika.VBazataAsync(baza =>
        baza.VariantGroupMembers.CountAsync(chlen => produkti.Contains(chlen.ProductId)));

    /// <summary>Редовете на членствата, за сравнение „преди = след“.</summary>
    private Task<List<(Guid Grupa, Guid Produkt, int Red)>> RedoveAsync(params Guid[] produkti) =>
        _fabrika.VBazataAsync(async baza => (await baza.VariantGroupMembers
                .AsNoTracking()
                .Where(chlen => produkti.Contains(chlen.ProductId))
                .OrderBy(chlen => chlen.SortOrder)
                .Select(chlen => new { chlen.VariantGroupId, chlen.ProductId, chlen.SortOrder })
                .ToListAsync())
            .Select(chlen => (chlen.VariantGroupId, chlen.ProductId, chlen.SortOrder))
            .ToList());
}
