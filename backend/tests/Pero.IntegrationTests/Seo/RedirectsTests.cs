using System.Net;
using System.Net.Http.Json;
using Pero.Domain.Seo;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Seo;

/// <summary>
/// Ръчните пренасочвания (Етап 6.5). Логиката е от Етап 3 — тук се проверява
/// онова, което само ръчният вход прави: отказ вместо тихо презаписване,
/// проверка за цикъл и свиване на веригата при въвеждане.
/// </summary>
[Collection(ApiCollection.Ime)]
public class RedirectsTests
{
    private readonly PeroApiFactory _fabrika;

    public RedirectsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Rachnoto_prenasochvane_se_sazdava_i_raboti()
    {
        var (klient, token) = await AdminAsync();

        var red = await SazdayAsync(klient, token, "/pr1-staro", "/pr1-novo");

        Assert.Equal("/pr1-staro", red.FromPath);
        Assert.Equal("/pr1-novo", red.ToPath);
        Assert.Equal(301, red.StatusCode);
        Assert.True(red.Manual);
        Assert.Equal(UrlRedirect.ReasonManual, red.Reason);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(HttpMethod.Get, "/pr1-staro");

        using var otgovor = await klient.SendAsync(zayavka);

        // Посредникът от Етап 3 поема реда без промяна: ръчният и
        // автоматичният ред са един и същ вид запис.
        Assert.Equal(HttpStatusCode.MovedPermanently, otgovor.StatusCode);
        Assert.Equal("/pr1-novo", otgovor.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Adres_kam_sebe_si_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var (kod, problem) = await OpitayAsync(klient, token, "/pr2-edno", "/pr2-edno");

        Assert.Equal(HttpStatusCode.BadRequest, kod);
        Assert.Equal("redirect.from_equals_to", problem?.Code);
    }

    [Fact]
    public async Task Zaet_adres_se_otkazva_vmesto_da_se_prezapishe()
    {
        var (klient, token) = await AdminAsync();

        await SazdayAsync(klient, token, "/pr3-staro", "/pr3-novo");

        var (kod, problem) = await OpitayAsync(klient, token, "/pr3-staro", "/pr3-drugo");

        // Тихото презаписване е вярно за автоматичния път; тук човекът не
        // вижда какво е имало.
        Assert.Equal(HttpStatusCode.Conflict, kod);
        Assert.Equal("redirect.from_taken", problem?.Code);
    }

    [Fact]
    public async Task Cikal_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        await SazdayAsync(klient, token, "/pr4-a", "/pr4-b");

        var (kod, problem) = await OpitayAsync(klient, token, "/pr4-b", "/pr4-a");

        Assert.Equal(HttpStatusCode.Conflict, kod);
        Assert.Equal("redirect.cycle", problem?.Code);
    }

    [Fact]
    public async Task Verigata_se_sviva_pri_vavezhdane()
    {
        var (klient, token) = await AdminAsync();

        await SazdayAsync(klient, token, "/pr5-a", "/pr5-b");

        var vtori = await SazdayAsync(klient, token, "/pr5-c", "/pr5-a");

        // Google следва до десет скока, но всеки скок е загубено време за
        // посетителя: записва се крайният адрес, не междинният.
        Assert.Equal("/pr5-b", vtori.ToPath);
    }

    [Fact]
    public async Task Adresat_se_normalizira()
    {
        var (klient, token) = await AdminAsync();

        var red = await SazdayAsync(klient, token, "/PR6-Staro/", "/pr6-novo/");

        // Посредникът сравнява точно, а пренесеният сайт носи адреси, писани
        // на ръка от хора.
        Assert.Equal("/pr6-staro", red.FromPath);
        Assert.Equal("/pr6-novo", red.ToPath);
    }

    [Fact]
    public async Task Palen_adres_i_parametri_se_otkazvat()
    {
        var (klient, token) = await AdminAsync();

        var (domein, _) = await OpitayAsync(klient, token, "https://chuzhd.bg/x", "/pr7-novo");
        var (parametar, _) = await OpitayAsync(klient, token, "/pr7-staro?page=2", "/pr7-novo");

        Assert.Equal(HttpStatusCode.BadRequest, domein);
        Assert.Equal(HttpStatusCode.BadRequest, parametar);
    }

    [Fact]
    public async Task Kod_302_se_pazi_a_307_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var red = await SazdayAsync(klient, token, "/pr8-staro", "/pr8-novo", kod: 302);

        Assert.Equal(302, red.StatusCode);

        var (otkaz, _) = await OpitayAsync(klient, token, "/pr8-drugo", "/pr8-novo", kod: 307);

        Assert.Equal(HttpStatusCode.BadRequest, otkaz);
    }

    [Fact]
    public async Task Spisakat_tarsi_v_dvata_adresa()
    {
        var (klient, token) = await AdminAsync();

        await SazdayAsync(klient, token, "/pr9-staro-tarsene", "/pr9-novo-tarsene");

        var poOt = await SpisakAsync(klient, token, "search=pr9-staro");
        var poKam = await SpisakAsync(klient, token, "search=pr9-novo");

        // Човекът помни единия от двата адреса, не знае кой е редът.
        Assert.Contains(poOt.Items, red => red.FromPath == "/pr9-staro-tarsene");
        Assert.Contains(poKam.Items, red => red.FromPath == "/pr9-staro-tarsene");
    }

    [Fact]
    public async Task Filtarat_razlichava_rachnite_ot_avtomatichnite()
    {
        var (klient, token) = await AdminAsync();

        await SazdayAsync(klient, token, "/pr10-rachno", "/pr10-cel");

        // Автоматичен ред: смяна на slug на марка (Етап 3).
        var marka = await SazdayAsync<MarkaDetailTyalo>(
            klient, token, "/api/brands",
            new { name = "Марка pr10", slug = "pr10-staro" });

        using var smyana = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            $"/api/brands/{marka.Id}",
            new { name = marka.Name, slug = "pr10-novo", isActive = true },
            token);

        using var otgovor = await klient.SendAsync(smyana);

        otgovor.EnsureSuccessStatusCode();

        var rachni = await SpisakAsync(klient, token, "manual=true&pageSize=200");
        var avtomatichni = await SpisakAsync(klient, token, "manual=false&pageSize=200");

        Assert.Contains(rachni.Items, red => red.FromPath == "/pr10-rachno");
        Assert.DoesNotContain(rachni.Items, red => red.FromPath == "/marka/pr10-staro");

        Assert.Contains(avtomatichni.Items, red => red.FromPath == "/marka/pr10-staro");
        Assert.DoesNotContain(avtomatichni.Items, red => red.FromPath == "/pr10-rachno");
    }

    [Fact]
    public async Task Iztrivaneto_maha_reda_i_vtoriyat_opit_e_404()
    {
        var (klient, token) = await AdminAsync();

        var red = await SazdayAsync(klient, token, "/pr11-staro", "/pr11-novo");

        var prviyat = await IztriyAsync(klient, token, red.Id);
        var vtoriyat = await IztriyAsync(klient, token, red.Id);

        Assert.Equal(HttpStatusCode.NoContent, prviyat);
        Assert.Equal(HttpStatusCode.NotFound, vtoriyat);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(HttpMethod.Get, "/pr11-staro");

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
    }

    [Fact]
    public async Task Redaktorat_vizhda_spisaka_no_ne_dobavya()
    {
        var klient = await _fabrika.KlientAsync();
        var redaktor = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        var spisak = await SpisakAsync(klient, redaktor.AccessToken, "pageSize=1");

        var (kod, _) = await OpitayAsync(klient, redaktor.AccessToken, "/pr12-staro", "/pr12-novo");

        // „Къде отива този стар адрес“ е въпрос и на човека от поддръжката;
        // промяната е за онези, които управляват адресите.
        Assert.True(spisak.Total >= 0);
        Assert.Equal(HttpStatusCode.Forbidden, kod);
    }

    // --- Помощници ------------------------------------------------------

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static async Task<PrenasochvaneTyalo> SazdayAsync(
        HttpClient klient,
        string token,
        string ot,
        string kam,
        int? kod = null)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/redirects",
            new { fromPath = ot, toPath = kam, statusCode = kod },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<PrenasochvaneTyalo>()
            ?? throw new InvalidOperationException("Създаването не върна тяло.");
    }

    private static async Task<(HttpStatusCode Kod, ProblemTyalo? Problem)> OpitayAsync(
        HttpClient klient,
        string token,
        string ot,
        string kam,
        int? kod = null)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/redirects",
            new { fromPath = ot, toPath = kam, statusCode = kod },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        return (otgovor.StatusCode, await otgovor.ProblemAsync());
    }

    private static async Task<PrenasochvaniyaStranicaTyalo> SpisakAsync(
        HttpClient klient,
        string token,
        string parametri)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/redirects?{parametri}", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<PrenasochvaniyaStranicaTyalo>()
            ?? throw new InvalidOperationException("Списъкът не върна тяло.");
    }

    private static async Task<HttpStatusCode> IztriyAsync(
        HttpClient klient,
        string token,
        Guid id)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, $"/api/redirects/{id}", accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        return otgovor.StatusCode;
    }

    private static async Task<T> SazdayAsync<T>(
        HttpClient klient,
        string token,
        string pat,
        object telo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(HttpMethod.Post, pat, telo, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<T>()
            ?? throw new InvalidOperationException($"{pat} не върна тяло.");
    }
}
