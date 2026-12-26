using System.Net;
using System.Net.Http.Json;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Таговете. Адресът им е уникален само в рамките на вида и самият вид влиза
/// в адреса — това е и причината смяната на вид да записва пренасочване.
/// </summary>
[Collection(ApiCollection.Ime)]
public class TagsTests
{
    private const string Povod = "Occasion";
    private const string Profesiya = "Profession";
    private const string Svoboden = "Free";

    private readonly PeroApiFactory _fabrika;

    public TagsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Edin_adres_pod_dva_vida_e_pozvolen()
    {
        var (klient, token) = await AdminAsync();

        var kakoPovod = await SazdayAsync(klient, token, Povod, "Коледа");
        var kakoEtiket = await SazdayAsync(klient, token, Svoboden, "Коледа");

        // Индексът е върху (Kind, Slug): „Коледа“ като повод и „Коледа“ като
        // вътрешен етикет са различни неща с различни адреси.
        Assert.Equal("koleda", kakoPovod.Slug);
        Assert.Equal("koleda", kakoEtiket.Slug);

        Assert.Equal("/podaraci/povod/koleda", kakoPovod.Url);

        // Свободният етикет е за вътрешна употреба и няма публична страница.
        Assert.Null(kakoEtiket.Url);
    }

    [Fact]
    public async Task Vtori_tag_sas_sashtiya_adres_i_vid_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        await SazdayAsync(klient, token, Povod, "Завършване");

        using var vtori = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/tags",
            new { kind = Povod, name = "Друго име", slug = "zavarshvane" },
            token);

        using var otgovor = await klient.SendAsync(vtori);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("taxonomy.slug_taken", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Smyanata_na_vid_prenasochva_adresa()
    {
        var (klient, token) = await AdminAsync();

        var tag = await SazdayAsync(klient, token, Povod, "За адвокат", slug: "za-advokat");

        Assert.Equal("/podaraci/povod/za-advokat", tag.Url);

        // Сбъркан вид е поправима грешка — но адресът носи вида, значи
        // поправката е смяна на публичния адрес.
        var sled = await PromeniAsync(klient, token, tag.Id, Profesiya, "За адвокат", "za-advokat");

        Assert.Equal("/podaraci/profesiya/za-advokat", sled.Url);

        var prenasochvaniya = await _fabrika.PrenasochvaniyaAsync("/podaraci/povod/za-advokat");
        var red = Assert.Single(prenasochvaniya);

        Assert.Equal("/podaraci/profesiya/za-advokat", red.ToPath);
        Assert.Equal(301, red.StatusCode);
    }

    [Fact]
    public async Task Svobodniyat_etiket_ne_prenasochva()
    {
        var (klient, token) = await AdminAsync();

        var tag = await SazdayAsync(
            klient, token, Svoboden, "Вътрешен етикет", slug: "vatreshen-etiket");

        await PromeniAsync(
            klient, token, tag.Id, Svoboden, "Вътрешен етикет", "vatreshen-etiket-nov");

        var vsichki = await _fabrika.PrenasochvaniyaAsync("/podaraci/");

        // Страница няма, значи няма и откъде да се пренасочва. Запис, който
        // сочи към несъществуващ адрес, е по-лош от 404.
        Assert.DoesNotContain(vsichki, red => red.FromPath.Contains("vatreshen-etiket"));
    }

    [Fact]
    public async Task Filtarat_po_vid_vrashta_samo_tozi_vid()
    {
        var (klient, token) = await AdminAsync();

        await SazdayAsync(klient, token, Povod, "Филтър рожден ден");
        await SazdayAsync(klient, token, Profesiya, "Филтър лекар");
        await SazdayAsync(klient, token, Profesiya, "Филтър архитект");

        var tarsene = Uri.EscapeDataString("Филтър");

        var profesii = await TagoveAsync(klient, token, $"?search={tarsene}&kind={Profesiya}");

        Assert.Equal(2, profesii.Total);
        Assert.All(profesii.Items, tag => Assert.Equal(Profesiya, tag.Kind));

        var vsichki = await TagoveAsync(klient, token, $"?search={tarsene}");

        Assert.Equal(3, vsichki.Total);

        using var nepoznat = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/tags?kind=Nepoznat", accessToken: token);

        using var otgovor = await klient.SendAsync(nepoznat);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    [Fact]
    public async Task Panelat_iska_dvesta_taga_navednazh()
    {
        var (klient, token) = await AdminAsync();

        // Заявката на формата на продукта. С таван 100 тя връщаше 400, а
        // формата казваше „Няма активни тагове.“ (Д14).
        var stranica = await TagoveAsync(klient, token, "?isActive=true&sort=name&page=1&pageSize=200");

        Assert.Equal(200, stranica.PageSize);
    }

    [Fact]
    public async Task Nepoznat_vid_pri_sazdavane_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/tags",
            new { kind = "Nesteshtestvuvasht", name = "Непознат вид" },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    [Fact]
    public async Task Tagat_se_trie()
    {
        var (klient, token) = await AdminAsync();

        var tag = await SazdayAsync(klient, token, Povod, "Триене таг");

        using var triene = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, "/api/tags/" + tag.Id, accessToken: token);
        using var iztrit = await klient.SendAsync(triene);

        Assert.Equal(HttpStatusCode.NoContent, iztrit.StatusCode);

        using var sled = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/tags/" + tag.Id, accessToken: token);
        using var nyama = await klient.SendAsync(sled);

        Assert.Equal(HttpStatusCode.NotFound, nyama.StatusCode);
        Assert.Equal("tag.not_found", (await nyama.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Redaktorat_chete_tagovete_no_ne_moze_da_pishe()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        using var chetene = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/tags", accessToken: sesiya.AccessToken);
        using var prochetenoto = await klient.SendAsync(chetene);

        Assert.Equal(HttpStatusCode.OK, prochetenoto.StatusCode);

        using var pisane = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/tags",
            new { kind = Povod, name = "Редакторски таг" },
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

    private static async Task<TagDetailTyalo> SazdayAsync(
        HttpClient klient,
        string token,
        string vid,
        string ime,
        string? slug = null)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/tags", new { kind = vid, name = ime, slug }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<TagDetailTyalo>()
            ?? throw new InvalidOperationException("Създаването на таг не върна тяло.");
    }

    private static async Task<TagDetailTyalo> PromeniAsync(
        HttpClient klient,
        string token,
        Guid id,
        string vid,
        string ime,
        string slug)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            "/api/tags/" + id,
            new { kind = vid, name = ime, slug, isActive = true },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<TagDetailTyalo>()
            ?? throw new InvalidOperationException("Промяната на таг не върна тяло.");
    }

    private static async Task<TagStranicaTyalo> TagoveAsync(
        HttpClient klient,
        string token,
        string zapitvane)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/tags" + zapitvane, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<TagStranicaTyalo>()
            ?? throw new InvalidOperationException("Списъкът с тагове не върна тяло.");
    }
}
