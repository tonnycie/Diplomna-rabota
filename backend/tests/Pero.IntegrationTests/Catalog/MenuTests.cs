using System.Net;
using System.Net.Http.Json;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests.Catalog;

/// <summary>
/// Менюто на витрината идва от категориите (Етап 3.7). Проверките са „съдържа“
/// и „не съдържа“, не по брой: базата е обща за колекцията и другите тестове
/// също създават категории.
/// </summary>
[Collection(ApiCollection.Ime)]
public class MenuTests
{
    private readonly PeroApiFactory _fabrika;

    public MenuTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Menyuto_vrashta_istinskoto_darvo_i_bez_token()
    {
        var (klient, token) = await AdminAsync();

        var koren = await SazdayAsync(klient, token, "Меню корен", slug: "menu-koren");
        var dete = await SazdayAsync(klient, token, "Меню дете", roditel: koren.Id);

        await SazdayAsync(klient, token, "Меню внук", roditel: dete.Id);

        // Без токен: менюто е на витрината, която никой не е влизал да гледа.
        using var otgovor = await klient.GetAsync("/api/navigation/menu");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var menu = await otgovor.Content.ReadFromJsonAsync<MenuVhodTyalo[]>() ?? [];

        var vhod = Assert.Single(menu, red => red.Id == "menu-koren");

        Assert.Equal("Меню корен", vhod.Label);
        Assert.True(vhod.HasPanel);
        Assert.Equal("Виж всички меню корен", vhod.AllLabel);

        // Децата стават рубрики, внуците — редове в тях.
        var kolona = Assert.Single(vhod.Columns, red => red.Title == "Меню дете");

        Assert.Contains("Меню внук", kolona.Items);
    }

    [Fact]
    public async Task Kategoriya_bez_deca_ostava_ploska_vrazka()
    {
        var (klient, token) = await AdminAsync();

        await SazdayAsync(klient, token, "Меню плоска", slug: "menu-ploska");

        var menu = await MenyutoAsync(klient);
        var vhod = Assert.Single(menu, red => red.Id == "menu-ploska");

        // Панел се строи само когато има какво да покаже: иначе менюто отваря
        // празна чиния под показалеца.
        Assert.False(vhod.HasPanel);
        Assert.Empty(vhod.Columns);
        Assert.Null(vhod.AllLabel);
    }

    [Fact]
    public async Task Skritata_kategoriya_ne_e_v_menyuto()
    {
        var (klient, token) = await AdminAsync();

        var neaktivna = await SazdayAsync(klient, token, "Меню неактивна", slug: "menu-neaktivna");
        var izvanMenyuto = await SazdayAsync(klient, token, "Меню извън", slug: "menu-izvan");

        await SkriyAsync(klient, token, neaktivna.Id, "Меню неактивна", "menu-neaktivna",
            isActive: false, showInMenu: true);

        await SkriyAsync(klient, token, izvanMenyuto.Id, "Меню извън", "menu-izvan",
            isActive: true, showInMenu: false);

        var menu = await MenyutoAsync(klient);

        Assert.DoesNotContain(menu, red => red.Id == "menu-neaktivna");
        Assert.DoesNotContain(menu, red => red.Id == "menu-izvan");
    }

    [Fact]
    public async Task Skrit_roditel_skriva_i_poddarvoto_si()
    {
        var (klient, token) = await AdminAsync();

        var roditel = await SazdayAsync(klient, token, "Меню скрит родител", slug: "menu-skrit");
        var dete = await SazdayAsync(klient, token, "Меню видимо дете", roditel.Id, "menu-vidimo");

        await SkriyAsync(klient, token, roditel.Id, "Меню скрит родител", "menu-skrit",
            isActive: true, showInMenu: false);

        var menu = await MenyutoAsync(klient);

        Assert.DoesNotContain(menu, red => red.Id == "menu-skrit");

        // Детето си е видимо, но път до него през менюто няма. Ако изскочеше
        // като главна категория, скриването на родителя щеше да ИЗВАДИ децата
        // му на по-видно място.
        Assert.DoesNotContain(menu, red => red.Id == "menu-vidimo");

        Assert.Equal("Меню видимо дете", dete.Name);
    }

    private async Task<(HttpClient Klient, string Token)> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        return (klient, sesiya.AccessToken);
    }

    private static async Task<MenuVhodTyalo[]> MenyutoAsync(HttpClient klient)
    {
        using var otgovor = await klient.GetAsync("/api/navigation/menu");

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<MenuVhodTyalo[]>() ?? [];
    }

    private static async Task<KategoriyaDetailTyalo> SazdayAsync(
        HttpClient klient,
        string token,
        string ime,
        Guid? roditel = null,
        string? slug = null)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Post,
            "/api/categories",
            new { parentId = roditel, name = ime, slug },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Created, otgovor.StatusCode);

        return await otgovor.Content.ReadFromJsonAsync<KategoriyaDetailTyalo>()
            ?? throw new InvalidOperationException("Създаването не върна тяло.");
    }

    private static async Task SkriyAsync(
        HttpClient klient,
        string token,
        Guid id,
        string ime,
        string slug,
        bool isActive,
        bool showInMenu)
    {
        using var zayavka = TestoviPomoshtnitsi.ZayavkaSTyalo(
            HttpMethod.Put,
            "/api/categories/" + id,
            new { name = ime, slug, isActive, showInMenu },
            token);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();
    }

    private sealed record MenuKolonaTyalo(string Title, string[] Items);

    private sealed record MenuVhodTyalo(
        string Id,
        string Label,
        MenuKolonaTyalo[] Columns,
        string? AllLabel,
        bool HasPanel);
}
