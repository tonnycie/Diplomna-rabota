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
/// Служителят и клиентът в ЕДИН списък (Р236, задача „Потребители“ — отменя
/// границата от Етап 9.4).
///
/// „Всички“ в панела показва всеки профил, като WordPress: администраторът
/// чете, изключва и сменя ролята и на клиент. Старите тестове пазеха
/// обратното; сега пазят новото — че клиентът СЕ вижда и СЕ управлява, а
/// безсмислените действия (покана до профил с парола) отказват по същността
/// си, не с „няма такъв“.
/// </summary>
[Collection(ApiCollection.Ime)]
public class SluzhitelIKlientTests
{
    private const string KlientskaParola = "Klientska-Parola-1";

    private readonly PeroApiFactory _fabrika;

    public SluzhitelIKlientTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    /// <summary>Критерий 2: „Всички“ показва и клиентите, с ролята им.</summary>
    [Fact]
    public async Task Spisakat_s_potrebiteli_pokazva_i_klientite()
    {
        var imeyl = await RegistriraySeAsync();
        var admin = await AdminAsync();

        using var otgovor = await admin.GetAsync($"/api/users?search={imeyl}&pageSize=50");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var stranica = await otgovor.Content.ReadFromJsonAsync<StranicaTyalo>();

        Assert.NotNull(stranica);
        var red = Assert.Single(stranica!.Items);
        Assert.Equal(imeyl, red.Email);
        Assert.Equal(Roles.Customer, red.Role);
    }

    [Fact]
    public async Task Spisakat_prodalzhava_da_pokazva_sluzhitelite()
    {
        var admin = await AdminAsync();

        using var otgovor = await admin.GetAsync(
            $"/api/users?search={PeroApiFactory.AdminImeyl}&pageSize=50");

        var stranica = await otgovor.Content.ReadFromJsonAsync<StranicaTyalo>();

        Assert.NotNull(stranica);
        Assert.Contains(stranica!.Items, red => red.Email == PeroApiFactory.AdminImeyl);
    }

    /// <summary>
    /// Ролята може да е всяка от базата (решение 2): клиент става управител
    /// от същия екран, а смяната сваля сесиите — както при служител.
    /// </summary>
    [Fact]
    public async Task Administratorat_moje_da_napravi_klienta_upravitel()
    {
        var imeyl = await RegistriraySeAsync();
        var id = await IdAsync(imeyl);
        var admin = await AdminAsync();

        using var otgovor = await admin.PutAsJsonAsync(
            $"/api/users/{id}",
            new { firstName = "Иван", lastName = "Иванов", role = Roles.Manager });

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Equal([Roles.Manager], await RoliAsync(imeyl));
    }

    [Fact]
    public async Task Klientskiyat_profil_se_chete_ot_admin_ekrana()
    {
        var imeyl = await RegistriraySeAsync();
        var id = await IdAsync(imeyl);
        var admin = await AdminAsync();

        using var otgovor = await admin.GetAsync($"/api/users/{id}");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var detayl = await otgovor.Content.ReadFromJsonAsync<DetaylTyalo>();

        Assert.NotNull(detayl);
        Assert.Equal(Roles.Customer, detayl!.Role);
        Assert.NotNull(detayl.TermsAcceptedAt);
    }

    [Fact]
    public async Task Klientat_se_izklyuchva_ot_admin_ekrana()
    {
        var imeyl = await RegistriraySeAsync();
        var id = await IdAsync(imeyl);
        var admin = await AdminAsync();

        using var otgovor = await admin.PostAsync($"/api/users/{id}/deactivate", null);

        Assert.Equal(HttpStatusCode.NoContent, otgovor.StatusCode);
        Assert.False(await AktivenAsync(imeyl));
    }

    [Fact]
    public async Task Sesiite_na_klienta_se_otmenyat_ot_admin_ekrana()
    {
        var imeyl = await RegistriraySeAsync();
        var id = await IdAsync(imeyl);
        var admin = await AdminAsync();

        using var otgovor = await admin.PostAsync($"/api/users/{id}/revoke-sessions", null);

        Assert.Equal(HttpStatusCode.NoContent, otgovor.StatusCode);
    }

    /// <summary>
    /// Покана до клиент пак няма смисъл — той си има парола. Отказът вече е
    /// по същността (409): екранът показва всички профили и „няма такъв“ би
    /// бил лъжа, която не пази нищо.
    /// </summary>
    [Fact]
    public async Task Pokana_do_klient_dava_409()
    {
        var imeyl = await RegistriraySeAsync();
        var id = await IdAsync(imeyl);
        var admin = await AdminAsync();

        using var otgovor = await admin.PostAsync($"/api/users/{id}/resend-invite", null);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
    }

    // --- Помощници ---------------------------------------------------------

    private async Task<string> RegistriraySeAsync()
    {
        var imeyl = $"granica-{Guid.CreateVersion7():N}@pero.bg";
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = imeyl,
                password = KlientskaParola,
                firstName = "Иван",
                lastName = "Иванов",
                username = $"granica-{Guid.CreateVersion7():N}"[..30],
                acceptTerms = true,
                acceptPrivacy = true,
            });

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

    private sealed record DetaylTyalo(Guid Id, string? Role, DateTimeOffset? TermsAcceptedAt);
}
