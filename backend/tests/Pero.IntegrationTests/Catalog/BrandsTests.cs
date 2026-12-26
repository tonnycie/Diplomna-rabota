using System.Net;
using System.Net.Http.Json;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Марките и сериите. Адресът на марката е уникален в целия магазин, затова
/// всеки тест си избира свои имена; адресът на серията е уникален само в
/// рамките на марката — точно това проверява първият тест.
/// </summary>
[Collection(ApiCollection.Ime)]
public class BrandsTests
{
    private readonly PeroApiFactory _fabrika;

    public BrandsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Seriya_s_edno_ime_pod_dve_marki_e_pozvolena()
    {
        var (klient, token) = await AdminAsync();

        var parker = await SazdayMarkaAsync(klient, token, "Parker");
        var waterman = await SazdayMarkaAsync(klient, token, "Waterman");

        var naParker = await SazdaySeriyaAsync(klient, token, parker.Id, "Classic");
        var naWaterman = await SazdaySeriyaAsync(klient, token, waterman.Id, "Classic");

        // Един и същ адрес под две марки: индексът е върху (BrandId, Slug),
        // не само върху Slug. Адресът е /marka/parker/classic.
        Assert.Equal("classic", naParker.Slug);
        Assert.Equal("classic", naWaterman.Slug);
        Assert.NotEqual(naParker.Id, naWaterman.Id);

        Assert.Equal("Parker", naParker.BrandName);
        Assert.Equal("waterman", naWaterman.BrandSlug);
    }

    [Fact]
    public async Task Vtora_seriya_sas_sashtiya_adres_pod_edna_marka_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var marka = await SazdayMarkaAsync(klient, token, "Заета серия");

        await SazdaySeriyaAsync(klient, token, marka.Id, "Повтаряща се");

        using var vtora = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            $"/api/brands/{marka.Id}/series",
            new { name = "Друго име", slug = "povtaryashta-se" },
            token);

        using var otgovor = await klient.SendAsync(vtora);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("taxonomy.slug_taken", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Zaet_adres_na_marka_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        await SazdayMarkaAsync(klient, token, "Зает адрес на марка");

        using var vtora = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/brands",
            new { name = "Съвсем друга", slug = "zaet-adres-na-marka" },
            token);

        using var otgovor = await klient.SendAsync(vtora);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("taxonomy.slug_taken", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Marka_sas_serii_ne_se_trie_a_praznata_se_trie()
    {
        var (klient, token) = await AdminAsync();

        var marka = await SazdayMarkaAsync(klient, token, "Триене марка");
        var seriya = await SazdaySeriyaAsync(klient, token, marka.Id, "Триене серия");

        using var sSerii = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, "/api/brands/" + marka.Id, accessToken: token);
        using var otkazano = await klient.SendAsync(sSerii);

        Assert.Equal(HttpStatusCode.Conflict, otkazano.StatusCode);
        Assert.Equal("brand.has_series", (await otkazano.ProblemAsync())?.Code);

        using var triyServiyata = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, "/api/series/" + seriya.Id, accessToken: token);
        using var seriyataIztrita = await klient.SendAsync(triyServiyata);

        Assert.Equal(HttpStatusCode.NoContent, seriyataIztrita.StatusCode);

        using var prazna = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, "/api/brands/" + marka.Id, accessToken: token);
        using var markataIztrita = await klient.SendAsync(prazna);

        Assert.Equal(HttpStatusCode.NoContent, markataIztrita.StatusCode);
    }

    [Fact]
    public async Task Smyanata_na_adres_na_marka_prenasochva_i_seriite()
    {
        var (klient, token) = await AdminAsync();

        var marka = await SazdayMarkaAsync(
            klient, token, "Пренасочване марка", slug: "prenasochvane-a");

        await SazdaySeriyaAsync(klient, token, marka.Id, "Серия едно", slug: "seriya-edno");
        await SazdaySeriyaAsync(klient, token, marka.Id, "Серия две", slug: "seriya-dve");

        await PromeniMarkaAsync(klient, token, marka.Id, "Пренасочване марка", "prenasochvane-b");

        var prenasochvaniya = await _fabrika.PrenasochvaniyaAsync("/marka/prenasochvane-a");

        // Три реда, не един: адресът на серията съдържа адреса на марката,
        // значи всяка серия също е сменила адрес. Без тези редове страниците
        // на сериите стават 404 — а точно те носят натрупания сигнал.
        Assert.Equal(3, prenasochvaniya.Count);
        Assert.All(prenasochvaniya, red => Assert.Equal(301, red.StatusCode));

        Assert.Contains(prenasochvaniya, red =>
            red.FromPath == "/marka/prenasochvane-a"
            && red.ToPath == "/marka/prenasochvane-b");

        Assert.Contains(prenasochvaniya, red =>
            red.FromPath == "/marka/prenasochvane-a/seriya-edno"
            && red.ToPath == "/marka/prenasochvane-b/seriya-edno");

        Assert.Contains(prenasochvaniya, red =>
            red.FromPath == "/marka/prenasochvane-a/seriya-dve"
            && red.ToPath == "/marka/prenasochvane-b/seriya-dve");
    }

    [Fact]
    public async Task Smyanata_na_adres_na_seriya_zapisva_301()
    {
        var (klient, token) = await AdminAsync();

        var marka = await SazdayMarkaAsync(klient, token, "Серийно пренасочване", slug: "seriyno");
        var seriya = await SazdaySeriyaAsync(klient, token, marka.Id, "Стара", slug: "stara");

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            "/api/series/" + seriya.Id,
            new { name = "Нова", slug = "nova", isActive = true },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        var prenasocheno = await _fabrika.PrenasochvaniyaAsync("/marka/seriyno/stara");
        var red = Assert.Single(prenasocheno);

        Assert.Equal("/marka/seriyno/nova", red.ToPath);

        // Подредбата не е подадена в заявката: трябва да е останала, а не да
        // е паднала на нула.
        var podrobna = await SeriyaAsync(klient, token, seriya.Id);

        Assert.Equal(seriya.SortOrder, podrobna.SortOrder);
    }

    [Fact]
    public async Task Podredbata_po_servara_varshi_rabota_i_mezhdu_stranitsite()
    {
        var (klient, token) = await AdminAsync();

        await SazdayMarkaAsync(klient, token, "Сортиране Гама");
        await SazdayMarkaAsync(klient, token, "Сортиране Алфа");
        await SazdayMarkaAsync(klient, token, "Сортиране Бета");

        var tarsene = Uri.EscapeDataString("Сортиране");

        // Страница от две: ако подредбата беше само в браузъра, тук щяха да
        // дойдат първите две по ред на създаване, тоест Гама и Алфа.
        var parva = await MarkiAsync(klient, token, $"?search={tarsene}&sort=name&pageSize=2&page=1");

        Assert.Equal(3, parva.Total);
        Assert.Equal(2, parva.Pages);
        Assert.Equal(
            new[] { "Сортиране Алфа", "Сортиране Бета" },
            parva.Items.Select(marka => marka.Name).ToArray());

        var vtora = await MarkiAsync(klient, token, $"?search={tarsene}&sort=name&pageSize=2&page=2");

        Assert.Equal(["Сортиране Гама"], vtora.Items.Select(marka => marka.Name).ToArray());

        var obratno = await MarkiAsync(
            klient, token, $"?search={tarsene}&sort=name&desc=true&pageSize=2");

        Assert.Equal(
            new[] { "Сортиране Гама", "Сортиране Бета" },
            obratno.Items.Select(marka => marka.Name).ToArray());

        // Непознато поле се отказва, вместо да се подмени тихо: инак човекът
        // вярва на ред, който не е поискал.
        using var nepoznato = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/brands?sort=nepoznato", accessToken: token);

        using var otgovor = await klient.SendAsync(nepoznato);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    [Fact]
    public async Task Panelat_iska_dvesta_marki_navednazh()
    {
        var (klient, token) = await AdminAsync();

        // Така иска марките филтърът на „Продукти“; формата на продукта и
        // купоните искат същия брой, но само включените. С таван 100
        // отговорът беше 400 и списъкът стоеше празен, а марката е
        // задължителна: продукт не можеше да се създаде (Д14).
        var stranica = await MarkiAsync(klient, token, "?sort=name&page=1&pageSize=200");

        Assert.Equal(200, stranica.PageSize);
    }

    [Fact]
    public async Task Seriite_se_chetat_pod_markata_a_nepoznatata_marka_e_404()
    {
        var (klient, token) = await AdminAsync();

        var marka = await SazdayMarkaAsync(klient, token, "Списък серии");

        await SazdaySeriyaAsync(klient, token, marka.Id, "Първа серия");
        await SazdaySeriyaAsync(klient, token, marka.Id, "Втора серия");

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/brands/{marka.Id}/series", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        var serii = await otgovor.Content.ReadFromJsonAsync<SeriyaRedTyalo[]>() ?? [];

        Assert.Equal(
            new[] { "Първа серия", "Втора серия" },
            serii.Select(seriya => seriya.Name).ToArray());

        // Детайлът на марката носи същите серии, за да не иска екранът две
        // заявки за един екран.
        var podrobna = await MarkaAsync(klient, token, marka.Id);

        Assert.Equal(2, podrobna.Series.Length);

        using var nepoznata = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/brands/{Guid.CreateVersion7()}/series", accessToken: token);

        using var nyama = await klient.SendAsync(nepoznata);

        Assert.Equal(HttpStatusCode.NotFound, nyama.StatusCode);
        Assert.Equal("brand.not_found", (await nyama.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Redaktorat_chete_markite_no_ne_moze_da_pishe()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        using var chetene = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/brands", accessToken: sesiya.AccessToken);
        using var prochetenoto = await klient.SendAsync(chetene);

        Assert.Equal(HttpStatusCode.OK, prochetenoto.StatusCode);

        using var pisane = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/brands",
            new { name = "Редакторска марка" },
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

    private static async Task<MarkaDetailTyalo> SazdayMarkaAsync(
        HttpClient klient,
        string token,
        string ime,
        string? slug = null)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/brands", new { name = ime, slug }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<MarkaDetailTyalo>()
            ?? throw new InvalidOperationException("Създаването на марка не върна тяло.");
    }

    private static async Task<SeriyaDetailTyalo> SazdaySeriyaAsync(
        HttpClient klient,
        string token,
        Guid marka,
        string ime,
        string? slug = null)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, $"/api/brands/{marka}/series", new { name = ime, slug }, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<SeriyaDetailTyalo>()
            ?? throw new InvalidOperationException("Създаването на серия не върна тяло.");
    }

    private static async Task PromeniMarkaAsync(
        HttpClient klient,
        string token,
        Guid id,
        string ime,
        string slug)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            "/api/brands/" + id,
            new { name = ime, slug, isActive = true },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();
    }

    private static async Task<MarkaStranicaTyalo> MarkiAsync(
        HttpClient klient,
        string token,
        string zapitvane)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/brands" + zapitvane, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<MarkaStranicaTyalo>()
            ?? throw new InvalidOperationException("Списъкът с марки не върна тяло.");
    }

    private static async Task<MarkaDetailTyalo> MarkaAsync(
        HttpClient klient,
        string token,
        Guid id)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/brands/" + id, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<MarkaDetailTyalo>()
            ?? throw new InvalidOperationException("Марката не върна тяло.");
    }

    private static async Task<SeriyaDetailTyalo> SeriyaAsync(
        HttpClient klient,
        string token,
        Guid id)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/series/" + id, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<SeriyaDetailTyalo>()
            ?? throw new InvalidOperationException("Серията не върна тяло.");
    }
}
