using System.Net;
using System.Net.Http.Json;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Йерархията на марките (WC „Parent Brand“): до 2 нива — марка → подмарка.
/// Трите отказа на правилото + изтриването на родител с подмарки. Имената
/// носят представката „МЙЕР9“.
/// </summary>
[Collection(ApiCollection.Ime)]
public class BrandHierarchyTests
{
    private readonly PeroApiFactory _fabrika;

    public BrandHierarchyTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Podmarka_se_sazdava_i_nosi_roditelya_si()
    {
        var (klient, token) = await AdminAsync();

        var roditel = await SazdayAsync(klient, token, new { name = "МЙЕР9 родител" });
        var podmarka = await SazdayAsync(
            klient, token, new { name = "МЙЕР9 дете", parentId = roditel.Id });

        Assert.Equal(roditel.Id, podmarka.ParentId);

        // И смяната на родителя през PUT пази правилата, но е позволена:
        // марките нямат пътища, родителят е просто поле.
        var drugRoditel = await SazdayAsync(klient, token, new { name = "МЙЕР9 втори родител" });

        await PutAsync(klient, token, podmarka.Id, new
        {
            name = "МЙЕР9 дете",
            isActive = true,
            parentId = drugRoditel.Id,
        });

        var sledPremestvane = await DetailAsync(klient, token, podmarka.Id);

        Assert.Equal(drugRoditel.Id, sledPremestvane.ParentId);

        // PUT без родител я прави пак главна (PUT заменя всичко).
        await PutAsync(klient, token, podmarka.Id, new
        {
            name = "МЙЕР9 дете",
            isActive = true,
        });

        Assert.Null((await DetailAsync(klient, token, podmarka.Id)).ParentId);
    }

    [Fact]
    public async Task Podmarka_na_podmarka_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        var koren = await SazdayAsync(klient, token, new { name = "МЙЕР9 корен за трето ниво" });
        var sreda = await SazdayAsync(
            klient, token, new { name = "МЙЕР9 среда", parentId = koren.Id });

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/brands",
            new { name = "МЙЕР9 трето ниво", parentId = sreda.Id },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("brand.depth_limit", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Marka_s_podmarki_ne_mozhe_da_stane_podmarka()
    {
        var (klient, token) = await AdminAsync();

        var roditel = await SazdayAsync(klient, token, new { name = "МЙЕР9 зает родител" });
        await SazdayAsync(klient, token, new { name = "МЙЕР9 заето дете", parentId = roditel.Id });
        var treta = await SazdayAsync(klient, token, new { name = "МЙЕР9 трета" });

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            "/api/brands/" + roditel.Id,
            new { name = "МЙЕР9 зает родител", isActive = true, parentId = treta.Id },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("brand.has_children", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Marka_ne_mozhe_da_e_roditel_na_sebe_si()
    {
        var (klient, token) = await AdminAsync();

        var marka = await SazdayAsync(klient, token, new { name = "МЙЕР9 сама на себе си" });

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            "/api/brands/" + marka.Id,
            new { name = "МЙЕР9 сама на себе си", isActive = true, parentId = marka.Id },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("brand.cycle", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Lipsvasht_roditel_se_otkazva()
    {
        var (klient, token) = await AdminAsync();

        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/brands",
            new { name = "МЙЕР9 без родител", parentId = Guid.CreateVersion7() },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
        Assert.Equal("brand.not_found", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Roditel_s_podmarki_ne_se_trie()
    {
        var (klient, token) = await AdminAsync();

        var roditel = await SazdayAsync(klient, token, new { name = "МЙЕР9 пазен родител" });
        var dete = await SazdayAsync(
            klient, token, new { name = "МЙЕР9 пазено дете", parentId = roditel.Id });

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, "/api/brands/" + roditel.Id, accessToken: token);
        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.Equal("brand.has_children", problem?.Code);
        Assert.Contains("подмарк", problem?.Title ?? string.Empty, StringComparison.Ordinal);

        // Детето пада първо, после родителят минава.
        using var triyDete = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, "/api/brands/" + dete.Id, accessToken: token);
        using var deteIztrito = await klient.SendAsync(triyDete);

        Assert.Equal(HttpStatusCode.NoContent, deteIztrito.StatusCode);

        using var triyRoditel = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Delete, "/api/brands/" + roditel.Id, accessToken: token);
        using var roditelIztrit = await klient.SendAsync(triyRoditel);

        Assert.Equal(HttpStatusCode.NoContent, roditelIztrit.StatusCode);
    }

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static async Task<MarkaDetailTyalo> SazdayAsync(
        HttpClient klient,
        string token,
        object tyalo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post, "/api/brands", tyalo, token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<MarkaDetailTyalo>()
            ?? throw new InvalidOperationException("Създаването не върна тяло.");
    }

    private static async Task PutAsync(HttpClient klient, string token, Guid id, object tyalo)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put, "/api/brands/" + id, tyalo, token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();
    }

    private static async Task<MarkaDetailTyalo> DetailAsync(
        HttpClient klient,
        string token,
        Guid id)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/brands/" + id, accessToken: token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<MarkaDetailTyalo>()
            ?? throw new InvalidOperationException("Детайлът не върна тяло.");
    }
}
