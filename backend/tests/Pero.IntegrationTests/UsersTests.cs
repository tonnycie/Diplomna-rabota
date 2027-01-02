using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Audit;
using Pero.Domain.Common;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

[Collection(ApiCollection.Ime)]
public class UsersTests
{
    private readonly PeroApiFactory _fabrika;

    public UsersTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Bez_token_vrashta_401()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
    }

    [Theory]
    [InlineData(PeroApiFactory.UpravitelImeyl)]
    [InlineData(PeroApiFactory.RedaktorImeyl)]
    public async Task Samo_administratorat_vijda_potrebitelite(string imeyl)
    {
        // Тук се дава и отнема достъп до целия панел. Управителят управлява
        // магазина, не хората в него.
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/users", accessToken: sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);
    }

    [Fact]
    public async Task Spisakat_vrashta_rolyata_i_sastoyanieto()
    {
        var stranica = await SpisakAsync("?pageSize=200");

        var admin = stranica.Items.First(red => red.Email == PeroApiFactory.AdminImeyl);
        var izklyuchen = stranica.Items.First(red => red.Email == PeroApiFactory.IzklyuchenImeyl);

        // Ролята идва от друга таблица; важното е, че се чете в същата
        // заявка, а не с по едно обръщане на ред.
        Assert.Equal(Roles.Administrator, admin.Role);
        Assert.True(admin.IsActive);
        Assert.True(admin.HasPassword);

        Assert.Equal(Roles.Editor, izklyuchen.Role);
        Assert.False(izklyuchen.IsActive);
    }

    [Fact]
    public async Task Tarseneto_hvashta_i_imeyla_i_imeneto()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();

        await PreimenuvayAsync(imeyl, "Теодосий", "Пероносец");

        var poImeyl = await SpisakAsync($"?search={Uri.EscapeDataString(imeyl)}");
        var poIme = await SpisakAsync("?search=Пероносец");

        Assert.Single(poImeyl.Items);
        Assert.Equal(imeyl, poImeyl.Items[0].Email);

        Assert.Contains(poIme.Items, red => red.Email == imeyl);
        Assert.Equal("Теодосий Пероносец", poIme.Items[0].FullName);
    }

    [Fact]
    public async Task Filtarat_po_rolya_i_po_aktivnost_raboti()
    {
        var administratori = await SpisakAsync($"?role={Uri.EscapeDataString(Roles.Administrator)}&pageSize=200");
        var izklyucheni = await SpisakAsync("?isActive=false&pageSize=200");

        Assert.All(administratori.Items, red => Assert.Equal(Roles.Administrator, red.Role));
        Assert.Contains(administratori.Items, red => red.Email == PeroApiFactory.AdminImeyl);

        Assert.All(izklyucheni.Items, red => Assert.False(red.IsActive));
        Assert.Contains(izklyucheni.Items, red => red.Email == PeroApiFactory.IzklyuchenImeyl);
    }

    [Fact]
    public async Task Nepoznata_rolya_vav_filtara_dava_prazen_spisak()
    {
        // Ролите вече са редове в базата (решение 8) и валидаторът не държи
        // списък. Непозната роля дава празен списък — а филтърът в панела
        // идва от броячите, които пращат само съществуващи роли.
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/users?role=Boss", accessToken: sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var stranica = await otgovor.Content.ReadFromJsonAsync<PotrebitelStranicaTyalo>();

        Assert.NotNull(stranica);
        Assert.Empty(stranica!.Items);
    }

    [Fact]
    public async Task Stranicirane_vrashta_poiskaniya_razmer()
    {
        var stranica = await SpisakAsync("?pageSize=2&page=1");

        Assert.Equal(2, stranica.Items.Length);
        Assert.True(stranica.Total > 2);
        Assert.True(stranica.Pages > 1);
    }

    [Fact]
    public async Task Detaylat_vrashta_sesii_i_istoriya()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var klient = await _fabrika.KlientAsync();

        // Две отворени сесии и един успешен вход в дневника.
        await klient.VlezAsync(imeyl);
        await klient.VlezAsync(imeyl);

        var detayl = await DetaylAsync(await IdAsync(imeyl));

        Assert.Equal(2, detayl.ActiveSessions);
        Assert.NotEmpty(detayl.RecentActivity);
        Assert.Contains(detayl.RecentActivity, red => red.Action == AuditActions.LoginSucceeded);
    }

    [Fact]
    public async Task Detayl_na_nepoznat_dava_404()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get,
            $"/api/users/{Guid.CreateVersion7()}",
            accessToken: sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
        Assert.Equal("users.not_found", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Redakciyata_smenya_imeneto_i_zapisva_v_dnevnika()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var id = await IdAsync(imeyl);

        await PreimenuvayAsync(imeyl, "Иван", "Петров");

        var detayl = await DetaylAsync(id);

        Assert.Equal("Иван", detayl.FirstName);
        Assert.Equal("Иван Петров", detayl.FullName);

        // Записът идва сам: AppUser е IAuditable, значи SaveChangesAsync го
        // хваща, без някой да вика дневника.
        Assert.Contains(
            detayl.RecentActivity,
            red => red.Action == AuditActions.For(Pero.Domain.Identity.AppUser.AuditType, AuditActions.Updated));
    }

    [Fact]
    public async Task Smyanata_na_rolya_otmenya_sesiite_i_se_zapisva()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync(Roles.Editor);
        var id = await IdAsync(imeyl);

        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        using var redakciya = await RedaktirayAsync(id, Roles.Manager);

        Assert.Equal(HttpStatusCode.OK, redakciya.StatusCode);

        // Ролите пътуват в самия access токен. Без отмяна човекът носи
        // старите си права, докато токенът не изтече — а refresh токенът му
        // издава нов със същите.
        using var sled = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", sesiya.RefreshCookie);
        using var otgovorSled = await klient.SendAsync(sled);

        Assert.Equal(HttpStatusCode.Unauthorized, otgovorSled.StatusCode);

        var detayl = await DetaylAsync(id);

        Assert.Equal(Roles.Manager, detayl.Role);
        Assert.Equal(0, detayl.ActiveSessions);

        // Ролята живее в UserRoles — таблица, която не е IAuditable. Затова
        // този запис е изричен; автоматичният не би го видял.
        Assert.Contains(
            detayl.RecentActivity,
            red => red.Action == AuditActions.UserRoleChanged);
    }

    [Fact]
    public async Task Nepoznata_rolya_pri_redakciya_dava_400()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();

        using var otgovor = await RedaktirayAsync(await IdAsync(imeyl), "Boss");

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
    }

    [Fact]
    public async Task Deaktivirneto_izhvarlya_vednaga_i_ne_pozvolyava_vhod()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var id = await IdAsync(imeyl);

        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        using var deaktivirane = await DeystvieAsync(id, "deactivate");

        Assert.Equal(HttpStatusCode.NoContent, deaktivirane.StatusCode);

        using var sled = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", sesiya.RefreshCookie);
        using var otgovorSled = await klient.SendAsync(sled);

        using var vhod = await klient.PostAsJsonAsync("/api/auth/login",
            new { email = imeyl, password = PeroApiFactory.Parola });

        Assert.Equal(HttpStatusCode.Unauthorized, otgovorSled.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, vhod.StatusCode);
    }

    [Fact]
    public async Task Deaktivirneto_e_idempotentno_i_se_varshta_obratno()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var id = await IdAsync(imeyl);

        using var parvo = await DeystvieAsync(id, "deactivate");
        using var vtoro = await DeystvieAsync(id, "deactivate");

        Assert.Equal(HttpStatusCode.NoContent, parvo.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, vtoro.StatusCode);
        Assert.False((await DetaylAsync(id)).IsActive);

        using var aktivirane = await DeystvieAsync(id, "activate");

        Assert.Equal(HttpStatusCode.NoContent, aktivirane.StatusCode);
        Assert.True((await DetaylAsync(id)).IsActive);

        var klient = await _fabrika.KlientAsync();
        using var vhod = await klient.PostAsJsonAsync("/api/auth/login",
            new { email = imeyl, password = PeroApiFactory.Parola });

        Assert.Equal(HttpStatusCode.OK, vhod.StatusCode);
    }

    [Fact]
    public async Task Administratorat_ne_moje_da_deaktivira_sebe_si()
    {
        // Иначе един клик оставя магазина без никого, който да го поправи.
        var id = await IdAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await DeystvieAsync(id, "deactivate");

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("users.self_deactivate", (await otgovor.ProblemAsync())?.Code);

        // И нищо не се е променило.
        Assert.True((await DetaylAsync(id)).IsActive);
    }

    [Fact]
    public async Task Administratorat_ne_moje_da_si_smeni_rolyata()
    {
        var id = await IdAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await RedaktirayAsync(id, Roles.Editor);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("users.self_role_change", (await otgovor.ProblemAsync())?.Code);

        Assert.Equal(Roles.Administrator, (await DetaylAsync(id)).Role);
    }

    [Fact]
    public async Task Otmyanata_na_sesii_ne_pipa_profila()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var id = await IdAsync(imeyl);

        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        using var otmyana = await DeystvieAsync(id, "revoke-sessions");

        Assert.Equal(HttpStatusCode.NoContent, otmyana.StatusCode);

        using var sled = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", sesiya.RefreshCookie);
        using var otgovorSled = await klient.SendAsync(sled);

        Assert.Equal(HttpStatusCode.Unauthorized, otgovorSled.StatusCode);

        // Профилът остава здрав: човекът може да влезе наново със същата
        // парола. Това е „забравил си телефона някъде“, не наказание.
        using var vhod = await klient.PostAsJsonAsync("/api/auth/login",
            new { email = imeyl, password = PeroApiFactory.Parola });

        Assert.Equal(HttpStatusCode.OK, vhod.StatusCode);

        var detayl = await DetaylAsync(id);

        Assert.True(detayl.IsActive);
        Assert.Contains(detayl.RecentActivity, red => red.Action == AuditActions.UserSessionsRevoked);
    }

    [Fact]
    public async Task Otmenenata_sesiya_ne_se_broi_za_krazhba()
    {
        // Администраторът е отменил сесиите; потребителят още не знае и
        // опитва да поднови. Това не е кражба и не бива да сваля сесията,
        // която току-що е отворил наново.
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var id = await IdAsync(imeyl);

        var klient = await _fabrika.KlientAsync();
        var stara = await klient.VlezAsync(imeyl);

        using var otmyana = await DeystvieAsync(id, "revoke-sessions");
        Assert.Equal(HttpStatusCode.NoContent, otmyana.StatusCode);

        var nova = await klient.VlezAsync(imeyl);

        using var sStarata = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", stara.RefreshCookie);
        using var otgovorStara = await klient.SendAsync(sStarata);

        Assert.Equal("auth.revoked_refresh_token", (await otgovorStara.ProblemAsync())?.Code);

        using var sNovata = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", nova.RefreshCookie);
        using var otgovorNova = await klient.SendAsync(sNovata);

        Assert.Equal(HttpStatusCode.OK, otgovorNova.StatusCode);
    }

    private Task<PotrebitelStranicaTyalo> SpisakAsync(string zapitvane) =>
        ChetiAsync<PotrebitelStranicaTyalo>("/api/users" + zapitvane);

    private Task<PotrebitelDetailTyalo> DetaylAsync(Guid id) =>
        ChetiAsync<PotrebitelDetailTyalo>($"/api/users/{id}");

    private async Task<T> ChetiAsync<T>(string pat)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, pat, accessToken: sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<T>()
            ?? throw new InvalidOperationException($"{pat} не върна тяло.");
    }

    private async Task<HttpResponseMessage> RedaktirayAsync(
        Guid id,
        string rolya,
        string? firstName = null,
        string? lastName = null)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Put, $"/api/users/{id}", accessToken: sesiya.AccessToken);

        zayavka.Content = JsonContent.Create(new
        {
            firstName,
            lastName,
            role = rolya,
        });

        return await klient.SendAsync(zayavka);
    }

    private async Task<HttpResponseMessage> DeystvieAsync(Guid id, string deystvie)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, $"/api/users/{id}/{deystvie}", accessToken: sesiya.AccessToken);

        return await klient.SendAsync(zayavka);
    }

    private async Task PreimenuvayAsync(string imeyl, string firstName, string lastName)
    {
        var id = await IdAsync(imeyl);
        var rolya = (await DetaylAsync(id)).Role ?? Roles.Editor;

        using var otgovor = await RedaktirayAsync(id, rolya, firstName, lastName);

        otgovor.EnsureSuccessStatusCode();
    }

    private Task<Guid> IdAsync(string imeyl) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .Users
                .AsNoTracking()
                .Where(user => user.Email == imeyl)
                .Select(user => user.Id)
                .FirstAsync());
}
