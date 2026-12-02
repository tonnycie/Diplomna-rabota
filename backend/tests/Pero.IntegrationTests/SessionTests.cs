using System.Net;
using System.Net.Http.Json;
using Pero.Domain.Common;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

[Collection(ApiCollection.Ime)]
public class SessionTests
{
    private readonly PeroApiFactory _fabrika;

    public SessionTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Me_bez_token_vrashta_401()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
    }

    [Fact]
    public async Task Me_s_token_vrashta_potrebitelya_i_rolite_mu()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/auth/me", accessToken: sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);
        var tyalo = await otgovor.Content.ReadFromJsonAsync<PotrebitelTyalo>();

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Equal(PeroApiFactory.RedaktorImeyl, tyalo?.Email);
        Assert.Contains(Roles.Editor, tyalo?.Roles ?? []);
    }

    [Theory]
    [InlineData(PeroApiFactory.AdminImeyl, HttpStatusCode.OK)]
    [InlineData(PeroApiFactory.UpravitelImeyl, HttpStatusCode.Forbidden)]
    [InlineData(PeroApiFactory.RedaktorImeyl, HttpStatusCode.Forbidden)]
    public async Task Rolyata_pazi_dostapa_a_ne_samo_skritata_vrazka(
        string imeyl,
        HttpStatusCode ochakvan)
    {
        // Панелът крие връзките по роля, но това е удобство за окото.
        // Забраната е тук, на сървъра.
        // В 1.3 проверката минава върху /api/users и политиката Admin —
        // /api/auth/admin-check отпада заедно с нея.
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/auth/admin-check", accessToken: sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(ochakvan, otgovor.StatusCode);
    }

    [Fact]
    public async Task Refresh_s_validna_biskvitka_dava_nova_biskvitka()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", sesiya.RefreshCookie);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var novaBiskvitka = otgovor.RefreshCookie();

        // Ротация: старата бисквитка се отменя и се издава нова. Без това
        // един открадван токен важи четиринайсет дни.
        Assert.NotNull(novaBiskvitka);
        Assert.NotEqual(sesiya.RefreshCookie, novaBiskvitka);
    }

    [Fact]
    public async Task Refresh_bez_biskvitka_vrashta_401()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsync("/api/auth/refresh", content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
        Assert.Equal("auth.no_refresh_token", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Povtorna_upotreba_na_biskvitka_otmenya_tsyalata_verizhka()
    {
        // Най-важната проверка за сигурност в проекта. Ако един refresh токен
        // се появи два пъти, някой има копие. Тогава пада и неговата сесия, и
        // тази на истинския собственик — по-добре двамата да влязат наново,
        // отколкото крадецът да остане вътре.
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.UpravitelImeyl);

        using var parvaZayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", sesiya.RefreshCookie);
        using var parviOtgovor = await klient.SendAsync(parvaZayavka);

        Assert.Equal(HttpStatusCode.OK, parviOtgovor.StatusCode);

        var vtoraBiskvitka = parviOtgovor.RefreshCookie();
        Assert.NotNull(vtoraBiskvitka);

        // Същата стара бисквитка, втори път.
        using var vtoraZayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", sesiya.RefreshCookie);
        using var vtoriOtgovor = await klient.SendAsync(vtoraZayavka);

        Assert.Equal(HttpStatusCode.Unauthorized, vtoriOtgovor.StatusCode);
        Assert.Equal("auth.token_reuse", (await vtoriOtgovor.ProblemAsync())?.Code);

        // И новата вече не важи: отменя се цялата верига, не само старото звено.
        using var tretaZayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", vtoraBiskvitka);
        using var tretiOtgovor = await klient.SendAsync(tretaZayavka);

        Assert.Equal(HttpStatusCode.Unauthorized, tretiOtgovor.StatusCode);
    }

    [Fact]
    public async Task Izhod_otmenya_biskvitkata()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.RedaktorImeyl);

        using var izhod = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/logout", sesiya.RefreshCookie, sesiya.AccessToken);
        using var otgovorNaIzhoda = await klient.SendAsync(izhod);

        Assert.Equal(HttpStatusCode.NoContent, otgovorNaIzhoda.StatusCode);

        using var sledIzhoda = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", sesiya.RefreshCookie);
        using var otgovorSledIzhoda = await klient.SendAsync(sledIzhoda);

        Assert.Equal(HttpStatusCode.Unauthorized, otgovorSledIzhoda.StatusCode);

        // Нарочно НЕ е „token_reuse“: никой не е крал нищо, потребителят
        // просто е излязъл. Разграничението има значение, защото кражбата
        // сваля цялата верига, а това тук не бива — иначе сесиите, оставени
        // живи при смяна на парола, падат щом другото устройство поднови.
        Assert.Equal(
            "auth.revoked_refresh_token",
            (await otgovorSledIzhoda.ProblemAsync())?.Code);
    }
}
