using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Common;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Задача „Потребители“, Етап 2: ролите са записи с права по петте политики,
/// а [Authorize] чете картата от базата с кеш. Най-важното тук: нова роля
/// получава точно правата си, а махането на право важи ВЕДНАГА, без нов вход
/// — токенът носи само ролята, политиката се оценява на сървъра.
/// </summary>
[Collection(ApiCollection.Ime)]
public class RoliZadachaTests
{
    private readonly PeroApiFactory _fabrika;

    public RoliZadachaTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Spisakat_pokazva_sistemnite_roli_s_pravata_im()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        var roli = await admin.GetFromJsonAsync<RolyaTyalo[]>("/api/roles");

        Assert.NotNull(roli);

        var administrator = Assert.Single(roli!, red => red.Name == Roles.Administrator);

        Assert.True(administrator.IsSystem);
        Assert.True(administrator.UsersCount >= 1);
        Assert.Equal(Policies.All.Order(), administrator.Policies.Order());

        // Афилиейт от сееда: несистемна, без права — показва, че собствените
        // роли се редактират и трият.
        var affiliate = Assert.Single(roli!, red => red.Name == "Афилиейт");

        Assert.False(affiliate.IsSystem);
        Assert.Empty(affiliate.Policies);

        var klient = Assert.Single(roli!, red => red.Name == Roles.Customer);

        Assert.True(klient.IsSystem);
        Assert.Empty(klient.Policies);
    }

    /// <summary>
    /// Критерий 8: потребител с нова роля с `policy.catalog` пише в каталога
    /// (201) и получава 403 на потребителите.
    /// </summary>
    [Fact]
    public async Task Nova_rolya_s_katalog_pishe_v_kataloga_i_ne_vizhda_potrebitelite()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var imeNaRolyata = await NovaRolyaAsync(admin, Policies.Catalog, Policies.Staff);

        var imeyl = await _fabrika.SazdayVremenenAsync(imeNaRolyata);
        var katalozhnik = await _fabrika.KatoAsync(imeyl);

        // Пише в каталога: категория + марка + продукт (201 по веригата).
        var osnova = await katalozhnik.OsnovaAsync(Prefiks());

        using var produkt = await katalozhnik.PostAsJsonAsync(
            "/api/products",
            ProduktPomoshtnitsi.TyaloNaProdukt(osnova, $"Продукт {Prefiks()}", null));

        Assert.Equal(HttpStatusCode.Created, produkt.StatusCode);

        // А потребителите са под policy.admin — 403.
        using var potrebiteli = await katalozhnik.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.Forbidden, potrebiteli.StatusCode);
    }

    /// <summary>
    /// Критерий 8: махането на право обръща резултата БЕЗ нов вход — същият
    /// токен, следващата заявка.
    /// </summary>
    [Fact]
    public async Task Mahaneto_na_pravo_vazhdi_vednaga_bez_nov_vhod()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var imeNaRolyata = await NovaRolyaAsync(admin, Policies.Catalog, Policies.Staff);
        var id = await IdNaRolyaAsync(admin, imeNaRolyata);

        var imeyl = await _fabrika.SazdayVremenenAsync(imeNaRolyata);
        var katalozhnik = await _fabrika.KatoAsync(imeyl);

        using var predi = await katalozhnik.PostAsJsonAsync(
            "/api/categories",
            new { name = $"Категория {Prefiks()}", slug = $"{Prefiks()}-kat" });

        Assert.Equal(HttpStatusCode.Created, predi.StatusCode);

        // Администраторът маха каталожното право.
        using var smyana = await admin.PutAsJsonAsync($"/api/roles/{id}", new
        {
            description = "Вече без каталог",
            policies = new[] { Policies.Staff },
        });

        Assert.Equal(HttpStatusCode.OK, smyana.StatusCode);

        // Същият клиент, същият токен — следващият опит е 403.
        using var sled = await katalozhnik.PostAsJsonAsync(
            "/api/categories",
            new { name = $"Категория {Prefiks()}", slug = $"{Prefiks()}-kat2" });

        Assert.Equal(HttpStatusCode.Forbidden, sled.StatusCode);
    }

    /// <summary>`permissions` връща точно правата на новата роля.</summary>
    [Fact]
    public async Task Permissions_vrashta_pravata_na_novata_rolya()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var imeNaRolyata = await NovaRolyaAsync(admin, Policies.Content);

        var imeyl = await _fabrika.SazdayVremenenAsync(imeNaRolyata);
        var chovek = await _fabrika.KatoAsync(imeyl);

        var prava = await chovek.GetFromJsonAsync<PravaTyalo>("/api/auth/permissions");

        Assert.NotNull(prava);
        Assert.Equal([Policies.Content], prava!.Policies);
    }

    [Fact]
    public async Task Sistemna_rolya_ne_se_redaktira_i_ne_se_trie()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var id = await IdNaRolyaAsync(admin, Roles.Editor);

        using var smyana = await admin.PutAsJsonAsync($"/api/roles/{id}", new
        {
            description = "Опит",
            policies = new[] { Policies.Admin },
        });

        Assert.Equal(HttpStatusCode.Conflict, smyana.StatusCode);
        Assert.Equal("roles.system_locked", (await smyana.ProblemAsync())?.Code);

        using var triene = await admin.DeleteAsync($"/api/roles/{id}");

        Assert.Equal(HttpStatusCode.Conflict, triene.StatusCode);
        Assert.Equal("roles.system_locked", (await triene.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Rolya_s_potrebiteli_ne_se_trie()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var imeNaRolyata = await NovaRolyaAsync(admin, Policies.Staff);
        var id = await IdNaRolyaAsync(admin, imeNaRolyata);

        await _fabrika.SazdayVremenenAsync(imeNaRolyata);

        using var triene = await admin.DeleteAsync($"/api/roles/{id}");

        Assert.Equal(HttpStatusCode.Conflict, triene.StatusCode);

        var problem = await triene.ProblemAsync();

        Assert.Equal("roles.has_users", problem?.Code);
        Assert.Contains("1", problem?.Title, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rolya_bez_potrebiteli_se_trie_zaedno_s_pravata()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var imeNaRolyata = await NovaRolyaAsync(admin, Policies.Orders);
        var id = await IdNaRolyaAsync(admin, imeNaRolyata);

        using var triene = await admin.DeleteAsync($"/api/roles/{id}");

        Assert.Equal(HttpStatusCode.NoContent, triene.StatusCode);

        var ostanaliPrava = await _fabrika.VBazataAsync(baza =>
            baza.RolePolicies.AsNoTracking().AnyAsync(red => red.RoleId == id));

        Assert.False(ostanaliPrava);
    }

    [Fact]
    public async Task Zaeto_ime_na_rolya_se_otkazva()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await admin.PostAsJsonAsync("/api/roles", new
        {
            name = Roles.Editor,
            policies = Array.Empty<string>(),
        });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    [Fact]
    public async Task Nepoznato_pravo_se_otkazva()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await admin.PostAsJsonAsync("/api/roles", new
        {
            name = $"Роля {Prefiks()}",
            policies = new[] { "policy.vsichko" },
        });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    /// <summary>
    /// Критерий 4 (остатъкът от Етап 1): последният активен администратор не
    /// се трие — дори от човек с policy.admin през нова роля. Проверката е
    /// по РОЛЯТА „Администратор“, не по политиката.
    /// </summary>
    [Fact]
    public async Task Posledniyat_administrator_ne_se_trie_i_ot_nova_admin_rolya()
    {
        var admin = await _fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var imeNaRolyata = await NovaRolyaAsync(admin, Policies.Admin, Policies.Staff);

        var imeyl = await _fabrika.SazdayVremenenAsync(imeNaRolyata);
        var vtoriAdmin = await _fabrika.KatoAsync(imeyl);

        var celta = await _fabrika.VBazataAsync(baza =>
            baza.Users.AsNoTracking()
                .Where(user => user.Email == PeroApiFactory.AdminImeyl)
                .Select(user => user.Id)
                .FirstAsync());

        using var otgovor = await vtoriAdmin.DeleteAsync($"/api/users/{celta}");

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("users.last_admin", (await otgovor.ProblemAsync())?.Code);
    }

    // --- Помощници ---------------------------------------------------------

    /// <summary>Нова роля с уникално име и дадените права; връща името.</summary>
    private static async Task<string> NovaRolyaAsync(HttpClient admin, params string[] prava)
    {
        var ime = $"Роля-{Guid.CreateVersion7():N}"[..20];

        using var otgovor = await admin.PostAsJsonAsync("/api/roles", new
        {
            name = ime,
            description = "Тестова роля",
            policies = prava,
        });

        otgovor.EnsureSuccessStatusCode();

        return ime;
    }

    private static async Task<Guid> IdNaRolyaAsync(HttpClient admin, string ime)
    {
        var roli = await admin.GetFromJsonAsync<RolyaTyalo[]>("/api/roles");

        return roli!.Single(red => red.Name == ime).Id;
    }

    /// <summary>Кратък уникален префикс за каталожните записи.</summary>
    private static string Prefiks() => $"rz{Guid.CreateVersion7():N}"[..10];

    private sealed record RolyaTyalo(
        Guid Id,
        string Name,
        string? Description,
        bool IsSystem,
        int UsersCount,
        string[] Policies);

    private sealed record PravaTyalo(string[] Policies);
}
