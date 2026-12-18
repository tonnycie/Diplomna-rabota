using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Common;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Границата между служител и клиент (Етап 9.4).
///
/// Клиентите живеят в същата таблица като служителите — един вход, една
/// ротация на токена (Р88) — но нямат работа в екрана, от който
/// администраторът кани хора и сменя роли. Тези тестове пазят границата от
/// двете страни: че клиентът не се появява там и че не може да бъде пипнат
/// оттам.
/// </summary>
[Collection(ApiCollection.Ime)]
public class SluzhitelIKlientTests
{
    private const string KlientskaParola = "Klientska-Parola-1";

    private readonly PeroApiFactory _fabrika;

    public SluzhitelIKlientTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    /// <summary>
    /// Критерий 7: клиентите не са в служебния списък. Филтърът по роля не
    /// помага — подразбирането му е „всички“, и точно то би заляло екрана.
    /// </summary>
    [Fact]
    public async Task Spisakat_s_potrebiteli_ne_pokazva_klienti()
    {
        var imeyl = await RegistriraySeAsync();
        var admin = await AdminAsync();

        using var otgovor = await admin.GetAsync($"/api/users?search={imeyl}&pageSize=50");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var stranica = await otgovor.Content.ReadFromJsonAsync<StranicaTyalo>();

        Assert.NotNull(stranica);
        Assert.Empty(stranica!.Items);
        Assert.Equal(0, stranica.Total);
    }

    [Fact]
    public async Task Spisakat_prodalzhava_da_pokazva_sluzhitelite()
    {
        var admin = await AdminAsync();

        using var otgovor = await admin.GetAsync("/api/users?pageSize=50");

        var stranica = await otgovor.Content.ReadFromJsonAsync<StranicaTyalo>();

        Assert.NotNull(stranica);
        Assert.Contains(stranica!.Items, red => red.Email == PeroApiFactory.AdminImeyl);
        Assert.All(stranica.Items, red => Assert.Contains(red.Role, Roles.All));
    }

    /// <summary>
    /// Най-важната проверка на подстъпката: администратор, който знае ид на
    /// клиент, НЕ може да го направи управител. Отказът е същият като за
    /// несъществуващ профил.
    /// </summary>
    [Fact]
    public async Task Administratorat_ne_moje_da_napravi_klienta_upravitel()
    {
        var imeyl = await RegistriraySeAsync();
        var id = await IdAsync(imeyl);
        var admin = await AdminAsync();

        using var otgovor = await admin.PutAsJsonAsync(
            $"/api/users/{id}",
            new { firstName = "Превзет", lastName = "Профил", role = Roles.Manager });

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);

        // И ролята е непокътната.
        Assert.Equal([Roles.Customer], await RoliAsync(imeyl));
    }

    [Fact]
    public async Task Klientskiyat_profil_ne_se_chete_ot_admin_ekrana()
    {
        var imeyl = await RegistriraySeAsync();
        var id = await IdAsync(imeyl);
        var admin = await AdminAsync();

        using var otgovor = await admin.GetAsync($"/api/users/{id}");

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
    }

    [Fact]
    public async Task Klientat_ne_se_izklyuchva_ot_admin_ekrana()
    {
        var imeyl = await RegistriraySeAsync();
        var id = await IdAsync(imeyl);
        var admin = await AdminAsync();

        using var otgovor = await admin.PostAsync($"/api/users/{id}/deactivate", null);

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
        Assert.True(await AktivenAsync(imeyl));
    }

    [Fact]
    public async Task Sesiite_na_klienta_ne_se_otmenyat_ot_admin_ekrana()
    {
        var imeyl = await RegistriraySeAsync();
        var id = await IdAsync(imeyl);
        var admin = await AdminAsync();

        using var otgovor = await admin.PostAsync($"/api/users/{id}/revoke-sessions", null);

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
    }

    /// <summary>
    /// Покана до клиент няма смисъл: той вече си има парола. Отказът обаче е
    /// „няма такъв“, не „вече има парола“ — вторият би потвърдил, че профилът
    /// съществува.
    /// </summary>
    [Fact]
    public async Task Pokana_do_klient_ne_se_prashta()
    {
        var imeyl = await RegistriraySeAsync();
        var id = await IdAsync(imeyl);
        var admin = await AdminAsync();

        using var otgovor = await admin.PostAsync($"/api/users/{id}/resend-invite", null);

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
    }

    // --- Помощници ---------------------------------------------------------

    private async Task<string> RegistriraySeAsync()
    {
        var imeyl = $"granica-{Guid.CreateVersion7():N}@pero.bg";
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/auth/register",
            new { email = imeyl, password = KlientskaParola, firstName = "Иван" });

        otgovor.EnsureSuccessStatusCode();

        return imeyl;
    }

    private async Task<HttpClient> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();

        using var vhod = await klient.PostAsJsonAsync("/api/auth/login",
            new { email = PeroApiFactory.AdminImeyl, password = PeroApiFactory.Parola });

        vhod.EnsureSuccessStatusCode();

        var tyalo = await vhod.Content.ReadFromJsonAsync<VhodTyalo>();

        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tyalo!.AccessToken);

        return klient;
    }

    private Task<Guid> IdAsync(string imeyl) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .Users
                .AsNoTracking()
                .Where(user => user.Email == imeyl)
                .Select(user => user.Id)
                .FirstAsync());

    private Task<bool> AktivenAsync(string imeyl) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .Users
                .AsNoTracking()
                .Where(user => user.Email == imeyl)
                .Select(user => user.IsActive)
                .FirstAsync());

    private Task<string[]> RoliAsync(string imeyl) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            return await baza.UserRoles
                .AsNoTracking()
                .Where(vrazka => baza.Users.Any(
                    user => user.Id == vrazka.UserId && user.Email == imeyl))
                .Join(
                    baza.Roles,
                    vrazka => vrazka.RoleId,
                    rolya => rolya.Id,
                    (_, rolya) => rolya.Name!)
                .ToArrayAsync();
        });

    private sealed record VhodTyalo(string AccessToken);

    private sealed record StranicaTyalo(RedTyalo[] Items, int Total);

    private sealed record RedTyalo(Guid Id, string Email, string Role);
}
