using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Категорийното дърво през истинското HTTP. Тестовете ползват една база за
/// цялата колекция, затова всеки си избира свои имена — там, където адресът
/// се проверява буквално, той е уникален за теста.
/// </summary>
[Collection(ApiCollection.Ime)]
public class CategoriesTests
{
    private readonly PeroApiFactory _fabrika;

    public CategoriesTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Darvo_ot_tri_nivo_se_sazdava_i_se_chete()
    {
        var (klient, token) = await AdminAsync();

        var koren = await SazdayAsync(klient, token, "Три нива корен");
        var sredno = await SazdayAsync(klient, token, "Три нива средно", koren.Id);
        var listo = await SazdayAsync(klient, token, "Три нива листо", sredno.Id);

        Assert.Equal(0, koren.Depth);
        Assert.Equal(1, sredno.Depth);
        Assert.Equal(2, listo.Depth);

        // Полетата, които заявката не е подала, трябва да са взели
        // подразбиранията от записа — иначе новата категория е скрита и не
        // влиза в менюто, без някой да го е искал.
        Assert.True(koren.IsActive);
        Assert.True(koren.ShowInMenu);

        var darvo = await DarvoAsync(klient, token);

        var vKoren = Assert.Single(darvo, vazel => vazel.Id == koren.Id);
        var vSredno = Assert.Single(vKoren.Children, vazel => vazel.Id == sredno.Id);
        var vListo = Assert.Single(vSredno.Children);

        Assert.Equal(listo.Id, vListo.Id);
        Assert.Empty(vListo.Children);

        // Трохите се четат от пътя, не от обхождане нагоре ред по ред.
        var podrobno = await DetailAsync(klient, token, listo.Id);

        Assert.Equal(
            new[] { koren.Id, sredno.Id, listo.Id },
            podrobno.Breadcrumbs.Select(troha => troha.Id).ToArray());
    }

    [Fact]
    public async Task Slugat_izliza_ot_imeto_po_zakona_za_transliteraciyata()
    {
        var (klient, token) = await AdminAsync();

        var pisalki = await SazdayAsync(klient, token, "Писалки с перо");
        var shtarkel = await SazdayAsync(klient, token, "Ъгълът на щъркела");

        Assert.Equal("pisalki-s-pero", pisalki.Slug);
        Assert.Equal("agalat-na-shtarkela", shtarkel.Slug);
    }

    [Fact]
    public async Task Vtora_kategoriya_sas_sashtiya_slug_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        await SazdayAsync(klient, token, "Зает адрес", slug: "zaet-adres");

        using var zayavka = STyalo(
            HttpMethod.Post,
            "/api/categories",
            new { name = "Друго име", slug = "zaet-adres" },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.Equal("taxonomy.slug_taken", problem?.Code);
    }

    [Fact]
    public async Task Premestvane_pod_svoeto_dete_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var roditel = await SazdayAsync(klient, token, "Цикъл родител");
        var dete = await SazdayAsync(klient, token, "Цикъл дете", roditel.Id);

        var podDeteto = await PremestiAsync(klient, token, roditel.Id, dete.Id);

        Assert.Equal(HttpStatusCode.Conflict, podDeteto.Kod);
        Assert.Equal("category.cycle", podDeteto.Problem?.Code);

        // И под себе си: същата опасност, но с един възел.
        var podSebe = await PremestiAsync(klient, token, roditel.Id, roditel.Id);

        Assert.Equal(HttpStatusCode.Conflict, podSebe.Kod);
        Assert.Equal("category.cycle", podSebe.Problem?.Code);
    }

    [Fact]
    public async Task Premestvaneto_obnovyava_patya_na_tsyaloto_poddarvo()
    {
        var (klient, token) = await AdminAsync();

        var staroDyado = await SazdayAsync(klient, token, "Местене старо дърво");
        var bashta = await SazdayAsync(klient, token, "Местене баща", staroDyado.Id);
        var vnuk = await SazdayAsync(klient, token, "Местене внук", bashta.Id);
        var novDyado = await SazdayAsync(klient, token, "Местене ново дърво");

        var premestvane = await PremestiAsync(klient, token, bashta.Id, novDyado.Id);

        Assert.Equal(HttpStatusCode.OK, premestvane.Kod);

        var podrobenBashta = await DetailAsync(klient, token, bashta.Id);
        var podrobenVnuk = await DetailAsync(klient, token, vnuk.Id);

        Assert.Equal(novDyado.Id, podrobenBashta.ParentId);
        Assert.Equal(1, podrobenBashta.Depth);

        // Внукът не е пипан от заявката, но пътят и дълбочината му трябва да
        // са последвали бащата — това е цената на материализирания път.
        Assert.Equal(2, podrobenVnuk.Depth);
        Assert.StartsWith(podrobenBashta.Path, podrobenVnuk.Path, StringComparison.Ordinal);
        Assert.Equal(
            new[] { novDyado.Id, bashta.Id, vnuk.Id },
            podrobenVnuk.Breadcrumbs.Select(troha => troha.Id).ToArray());
    }

    [Fact]
    public async Task Smyana_na_slug_zapisva_301_a_vtorata_ne_pravi_veriga()
    {
        var (klient, token) = await AdminAsync();

        var kategoriya = await SazdayAsync(klient, token, "Верига", slug: "veriga-a");

        await PromeniSlugAsync(klient, token, kategoriya.Id, "Верига", "veriga-b");
        await PromeniSlugAsync(klient, token, kategoriya.Id, "Верига", "veriga-c");

        var prenasochvaniya = await PrenasochvaniyaAsync("/kategoriya/veriga-");

        // Двата стари адреса сочат към живия, не един към друг: верига от
        // две пренасочвания Google третира като загуба на сигнал.
        Assert.Equal(2, prenasochvaniya.Count);
        Assert.All(prenasochvaniya, red => Assert.Equal("/kategoriya/veriga-c", red.ToPath));
        Assert.All(prenasochvaniya, red => Assert.Equal(301, red.StatusCode));

        Assert.Contains(prenasochvaniya, red => red.FromPath == "/kategoriya/veriga-a");
        Assert.Contains(prenasochvaniya, red => red.FromPath == "/kategoriya/veriga-b");
        Assert.DoesNotContain(prenasochvaniya, red => red.FromPath == "/kategoriya/veriga-c");
    }

    [Fact]
    public async Task Vrashtaneto_kam_star_slug_maha_prenasochvaneto()
    {
        var (klient, token) = await AdminAsync();

        var kategoriya = await SazdayAsync(klient, token, "Обратно", slug: "obratno-a");

        await PromeniSlugAsync(klient, token, kategoriya.Id, "Обратно", "obratno-b");
        await PromeniSlugAsync(klient, token, kategoriya.Id, "Обратно", "obratno-a");

        var prenasochvaniya = await PrenasochvaniyaAsync("/kategoriya/obratno-");

        // Адресът пак е жив. Пренасочване ОТ него би пратило посетителя
        // другаде — тоест в кръг.
        Assert.DoesNotContain(prenasochvaniya, red => red.FromPath == "/kategoriya/obratno-a");

        var edinstveno = Assert.Single(prenasochvaniya);

        Assert.Equal("/kategoriya/obratno-b", edinstveno.FromPath);
        Assert.Equal("/kategoriya/obratno-a", edinstveno.ToPath);
    }

    [Fact]
    public async Task Kategoriya_s_deca_ne_se_trie_a_bezdetnata_se_trie()
    {
        var (klient, token) = await AdminAsync();

        var roditel = await SazdayAsync(klient, token, "Триене родител");
        var dete = await SazdayAsync(klient, token, "Триене дете", roditel.Id);

        using var sDete = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, "/api/categories/" + roditel.Id, accessToken: token);
        using var otkazano = await klient.SendAsync(sDete);

        Assert.Equal(HttpStatusCode.Conflict, otkazano.StatusCode);
        Assert.Equal("category.has_children", (await otkazano.ProblemAsync())?.Code);

        using var bezDeca = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, "/api/categories/" + dete.Id, accessToken: token);
        using var iztrito = await klient.SendAsync(bezDeca);

        Assert.Equal(HttpStatusCode.NoContent, iztrito.StatusCode);

        using var sled = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/categories/" + dete.Id, accessToken: token);
        using var nyama = await klient.SendAsync(sled);

        Assert.Equal(HttpStatusCode.NotFound, nyama.StatusCode);
    }

    [Fact]
    public async Task Prenomeriraneto_podrezhda_decata_i_otkazva_chastichen_spisak()
    {
        var (klient, token) = await AdminAsync();

        var roditel = await SazdayAsync(klient, token, "Подредба родител");
        var parvo = await SazdayAsync(klient, token, "Подредба първо", roditel.Id);
        var vtoro = await SazdayAsync(klient, token, "Подредба второ", roditel.Id);
        var treto = await SazdayAsync(klient, token, "Подредба трето", roditel.Id);

        // Новите влизат най-отзад, в реда на създаването.
        Assert.Equal([0, 1, 2], new[] { parvo.SortOrder, vtoro.SortOrder, treto.SortOrder });

        using var obratno = STyalo(
            HttpMethod.Post,
            "/api/categories/reorder",
            new { parentId = roditel.Id, ids = new[] { treto.Id, vtoro.Id, parvo.Id } },
            token);

        using var podredeno = await klient.SendAsync(obratno);

        Assert.Equal(HttpStatusCode.NoContent, podredeno.StatusCode);

        var podrobno = await DetailAsync(klient, token, roditel.Id);

        Assert.Equal(
            new[] { treto.Id, vtoro.Id, parvo.Id },
            podrobno.Children.Select(dete => dete.Id).ToArray());

        // Частичната подредба оставя дупки и два възела с един номер.
        using var chastichno = STyalo(
            HttpMethod.Post,
            "/api/categories/reorder",
            new { parentId = roditel.Id, ids = new[] { parvo.Id, vtoro.Id } },
            token);

        using var otkazano = await klient.SendAsync(chastichno);

        Assert.Equal(HttpStatusCode.BadRequest, otkazano.StatusCode);
        Assert.Equal("category.reorder_mismatch", (await otkazano.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Sedmoto_nivo_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        Guid? roditel = null;

        for (var nivo = 1; nivo <= 6; nivo++)
        {
            var vazel = await SazdayAsync(klient, token, $"Таван ниво {nivo}", roditel);

            Assert.Equal(nivo - 1, vazel.Depth);

            roditel = vazel.Id;
        }

        using var sedmo = STyalo(
            HttpMethod.Post,
            "/api/categories",
            new { parentId = roditel, name = "Таван ниво 7" },
            token);

        using var otgovor = await klient.SendAsync(sedmo);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("category.depth_limit", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Redaktorat_chete_darvoto_no_ne_moze_da_pishe()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        using var chetene = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/categories", accessToken: sesiya.AccessToken);
        using var prochetenoto = await klient.SendAsync(chetene);

        Assert.Equal(HttpStatusCode.OK, prochetenoto.StatusCode);

        using var pisane = STyalo(
            HttpMethod.Post,
            "/api/categories",
            new { name = "Редакторска категория" },
            sesiya.AccessToken);

        using var otkazano = await klient.SendAsync(pisane);

        Assert.Equal(HttpStatusCode.Forbidden, otkazano.StatusCode);
    }

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static HttpRequestMessage STyalo(
        HttpMethod metod,
        string pat,
        object tyalo,
        string token)
    {
        var zayavka = TestoviPomoshtnitsi.Zayavka(metod, pat, accessToken: token);

        zayavka.Content = JsonContent.Create(tyalo);

        return zayavka;
    }

    private static async Task<KategoriyaDetailTyalo> SazdayAsync(
        HttpClient klient,
        string token,
        string ime,
        Guid? roditel = null,
        string? slug = null)
    {
        using var zayavka = STyalo(
            HttpMethod.Post,
            "/api/categories",
            new { parentId = roditel, name = ime, slug },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<KategoriyaDetailTyalo>()
            ?? throw new InvalidOperationException("Създаването не върна тяло.");
    }

    private static async Task<KategoriyaVazelTyalo[]> DarvoAsync(HttpClient klient, string token)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/categories", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<KategoriyaVazelTyalo[]>() ?? [];
    }

    private static async Task<KategoriyaDetailTyalo> DetailAsync(
        HttpClient klient,
        string token,
        Guid id)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/categories/" + id, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<KategoriyaDetailTyalo>()
            ?? throw new InvalidOperationException("Детайлът не върна тяло.");
    }

    private static async Task<(HttpStatusCode Kod, ProblemTyalo? Problem)> PremestiAsync(
        HttpClient klient,
        string token,
        Guid id,
        Guid? novRoditel,
        int? poziciya = null)
    {
        using var zayavka = STyalo(
            HttpMethod.Post,
            $"/api/categories/{id}/move",
            new { parentId = novRoditel, position = poziciya },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.IsSuccessStatusCode
            ? (otgovor.StatusCode, null)
            : (otgovor.StatusCode, await otgovor.ProblemAsync());
    }

    private static async Task PromeniSlugAsync(
        HttpClient klient,
        string token,
        Guid id,
        string ime,
        string slug)
    {
        using var zayavka = STyalo(
            HttpMethod.Put,
            "/api/categories/" + id,
            new { name = ime, slug, isActive = true, showInMenu = true },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();
    }

    /// <summary>
    /// Пренасочванията с даден начален адрес, направо от базата: четенето им
    /// идва с витрината в Етап 7, а таблицата се пълни от сега.
    /// </summary>
    private Task<List<PrenasochvaneRed>> PrenasochvaniyaAsync(string nachalo) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.UrlRedirects
                .AsNoTracking()
                .Where(red => red.FromPath.StartsWith(nachalo))
                .Select(red => new PrenasochvaneRed(red.FromPath, red.ToPath, red.StatusCode))
                .ToListAsync();
        });

    private sealed record PrenasochvaneRed(string FromPath, string ToPath, int StatusCode);
}
