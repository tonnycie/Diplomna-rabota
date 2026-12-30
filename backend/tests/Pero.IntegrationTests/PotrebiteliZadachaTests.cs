using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Audit;
using Pero.Domain.Common;
using Pero.Domain.Orders;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Задача „Потребители“, Етап 1: вход с потребителско име, „Запомни ме“,
/// броячите, изтриването, връзката за парола, адресите за панела и смяната
/// на собственото потребителско име.
/// </summary>
[Collection(ApiCollection.Ime)]
public class PotrebiteliZadachaTests
{
    private const string KlientskaParola = "Klientska-Parola-1";

    private readonly PeroApiFactory _fabrika;

    public PotrebiteliZadachaTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // --- Вход с потребителско име или имейл (решение 5) ---------------------

    [Fact]
    public async Task Vhod_s_potrebitelsko_ime_raboti()
    {
        var klient = await _fabrika.KlientAsync();

        // Името на администратора е изведено от имейла: admin@pero.bg → admin.
        using var vhod = await klient.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "admin", password = PeroApiFactory.Parola });

        Assert.Equal(HttpStatusCode.OK, vhod.StatusCode);
    }

    [Fact]
    public async Task Vhod_s_imeyl_prodalzhava_da_raboti()
    {
        var klient = await _fabrika.KlientAsync();

        using var vhod = await klient.PostAsJsonAsync(
            "/api/auth/login",
            new { email = PeroApiFactory.AdminImeyl, password = PeroApiFactory.Parola });

        Assert.Equal(HttpStatusCode.OK, vhod.StatusCode);
    }

    /// <summary>Непознато име дава същия отказ като грешна парола.</summary>
    [Fact]
    public async Task Nepoznato_ime_dava_sashtiya_otkaz()
    {
        var klient = await _fabrika.KlientAsync();

        using var vhod = await klient.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "nyama-takova-ime", password = PeroApiFactory.Parola });

        Assert.Equal(HttpStatusCode.Unauthorized, vhod.StatusCode);
        Assert.Equal("auth.invalid_credentials", (await vhod.ProblemAsync())?.Code);
    }

    // --- „Запомни ме“ (решение 13) ------------------------------------------

    /// <summary>
    /// Критерий 5: без отметката бисквитката е сесийна (без Expires) и ОСТАВА
    /// сесийна след /api/auth/refresh — изборът се пази върху самия токен.
    /// </summary>
    [Fact]
    public async Task Bez_zapomni_me_biskvitkata_e_sesiyna_i_sled_refresh()
    {
        var klient = await _fabrika.KlientAsync();

        using var vhod = await klient.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                email = PeroApiFactory.AdminImeyl,
                password = PeroApiFactory.Parola,
                rememberMe = false,
            });

        Assert.Equal(HttpStatusCode.OK, vhod.StatusCode);
        Assert.DoesNotContain(
            "expires=",
            SetCookieRed(vhod),
            StringComparison.OrdinalIgnoreCase);

        var biskvitka = vhod.RefreshCookie();
        Assert.NotNull(biskvitka);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", refreshCookie: biskvitka);
        using var podnoveno = await klient.SendAsync(zayavka);

        Assert.Equal(HttpStatusCode.OK, podnoveno.StatusCode);
        Assert.DoesNotContain(
            "expires=",
            SetCookieRed(podnoveno),
            StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Панелът не праща полето — подразбирането е true и бисквитката е
    /// постоянна, както досега.
    /// </summary>
    [Fact]
    public async Task Bez_poleto_biskvitkata_e_postoyanna_kakto_dosega()
    {
        var klient = await _fabrika.KlientAsync();

        using var vhod = await klient.PostAsJsonAsync(
            "/api/auth/login",
            new { email = PeroApiFactory.AdminImeyl, password = PeroApiFactory.Parola });

        Assert.Contains(
            "expires=",
            SetCookieRed(vhod),
            StringComparison.OrdinalIgnoreCase);
    }

    // --- Изгубена парола с име или имейл (решение 14) -----------------------

    [Fact]
    public async Task Zabravena_parola_priema_i_potrebitelsko_ime()
    {
        var klient = await _fabrika.KlientAsync();

        var predi = await BroyPismaAsync(PeroApiFactory.RedaktorImeyl);

        using var zayavka = await klient.PostAsJsonAsync(
            "/api/auth/forgot-password", new { email = "redaktor" });

        Assert.Equal(HttpStatusCode.NoContent, zayavka.StatusCode);
        Assert.Equal(predi + 1, await BroyPismaAsync(PeroApiFactory.RedaktorImeyl));
    }

    [Fact]
    public async Task Zabravena_parola_s_nepoznato_ime_pak_vrashta_204()
    {
        var klient = await _fabrika.KlientAsync();

        using var zayavka = await klient.PostAsJsonAsync(
            "/api/auth/forgot-password", new { email = "nyama-takova-ime" });

        Assert.Equal(HttpStatusCode.NoContent, zayavka.StatusCode);
    }

    // --- Броячите (решение 2) -----------------------------------------------

    [Fact]
    public async Task Counts_vrashta_obshtiya_broy_i_rolite_s_hora()
    {
        await NovKlientAsync();

        var admin = await AdminAsync();

        using var otgovor = await admin.GetAsync("/api/users/counts");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var broyachi = await otgovor.Content.ReadFromJsonAsync<BroyachiTyalo>();

        Assert.NotNull(broyachi);
        Assert.True(broyachi!.Total > 0);
        Assert.Contains(broyachi.Roles, red => red.Role == Roles.Administrator && red.Count >= 1);
        Assert.Contains(broyachi.Roles, red => red.Role == Roles.Customer && red.Count >= 1);
        Assert.All(broyachi.Roles, red => Assert.True(red.Count > 0));

        // Сборът по роли не надхвърля общия брой (профил носи най-много една).
        Assert.True(broyachi.Roles.Sum(red => red.Count) <= broyachi.Total);
    }

    // --- Изтриване (решение 6) ----------------------------------------------

    [Fact]
    public async Task Sobstveniyat_profil_ne_se_trie()
    {
        var admin = await AdminAsync();
        var id = await IdAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await admin.DeleteAsync($"/api/users/{id}");

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("users.self_delete", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Profil_s_porachki_ne_se_trie_a_tekstat_predlaga_izklyuchvane()
    {
        var (_, imeyl) = await NovKlientAsync();
        var id = await IdAsync(imeyl);

        // Направо в базата: поръчка през магазина влачи каталог и наличности,
        // а тук е важен само редът с имейла.
        await _fabrika.VBazataAsync(async baza =>
        {
            baza.Orders.Add(new Order
            {
                Id = Guid.CreateVersion7(),
                Number = $"PERO-0000-{Random.Shared.Next(100000, 999999)}",
                Email = imeyl,
                AccessToken = Guid.NewGuid().ToString("N"),
            });

            return await baza.SaveChangesAsync();
        });

        var admin = await AdminAsync();

        using var otgovor = await admin.DeleteAsync($"/api/users/{id}");

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.Equal("users.has_orders", problem?.Code);
        Assert.Contains("Изключи профила", problem?.Title, StringComparison.Ordinal);
    }

    /// <summary>
    /// Отказана поръчка не брои (Р160) и не спира изтриването, но не бива да
    /// остане да сочи към изчезнал профил.
    /// </summary>
    [Fact]
    public async Task Otkazana_porachka_ne_spira_izrivaneto_i_se_otvarzva()
    {
        var (_, imeyl) = await NovKlientAsync();
        var id = await IdAsync(imeyl);

        var porachkaId = await _fabrika.VBazataAsync(async baza =>
        {
            var porachka = new Order
            {
                Id = Guid.CreateVersion7(),
                Number = $"PERO-0000-{Random.Shared.Next(100000, 999999)}",
                Email = imeyl,
                UserId = id,
                Status = OrderStatus.Otkazana,
                AccessToken = Guid.NewGuid().ToString("N"),
            };

            baza.Orders.Add(porachka);
            await baza.SaveChangesAsync();

            return porachka.Id;
        });

        var admin = await AdminAsync();

        using var otgovor = await admin.DeleteAsync($"/api/users/{id}");

        Assert.Equal(HttpStatusCode.NoContent, otgovor.StatusCode);

        var ostanala = await _fabrika.VBazataAsync(baza =>
            baza.Orders.AsNoTracking().FirstAsync(red => red.Id == porachkaId));

        Assert.Null(ostanala.UserId);
        Assert.Equal(imeyl, ostanala.Email);
    }

    /// <summary>
    /// Критерий 4: изтриването маха профила, адресите и количката; дневникът
    /// остава и получава ред `user.deleted`.
    /// </summary>
    [Fact]
    public async Task Iztrivaneto_maha_lichnite_zapisi_a_dnevnikat_ostava()
    {
        var (klient, imeyl) = await NovKlientAsync();
        var id = await IdAsync(imeyl);

        // Адрес с фирмени данни — и той трябва да изчезне.
        using var adres = await klient.PostAsJsonAsync("/api/account/addresses", new
        {
            label = "Офис",
            recipientName = "Иван Иванов",
            phone = "0888123456",
            country = "България",
            city = "София",
            postalCode = "1000",
            line1 = "бул. Витоша 1",
            isCompany = true,
            companyName = "Перо ЕООД",
            companyRegistrationNumber = "123456789",
            companyResponsiblePerson = "Иван Иванов",
        });

        adres.EnsureSuccessStatusCode();

        var dnevnikPredi = await _fabrika.VBazataAsync(baza =>
            baza.AuditLogs.AsNoTracking().CountAsync(red => red.UserEmail == imeyl));

        Assert.True(dnevnikPredi > 0);

        var admin = await AdminAsync();

        using var otgovor = await admin.DeleteAsync($"/api/users/{id}");

        Assert.Equal(HttpStatusCode.NoContent, otgovor.StatusCode);

        var sledTova = await _fabrika.VBazataAsync(async baza => new
        {
            Profil = await baza.Users.AsNoTracking().AnyAsync(red => red.Id == id),
            Adresi = await baza.CustomerAddresses.AsNoTracking()
                .AnyAsync(red => red.UserId == id),
            Kolichki = await baza.Carts.AsNoTracking().AnyAsync(red => red.UserId == id),
            Sesii = await baza.RefreshTokens.AsNoTracking().AnyAsync(red => red.UserId == id),
            Dnevnik = await baza.AuditLogs.AsNoTracking()
                .CountAsync(red => red.UserEmail == imeyl),
            ImaIztrit = await baza.AuditLogs.AsNoTracking().AnyAsync(red =>
                red.Action == "user.deleted" && red.EntityId == id.ToString()),
        });

        Assert.False(sledTova.Profil);
        Assert.False(sledTova.Adresi);
        Assert.False(sledTova.Kolichki);
        Assert.False(sledTova.Sesii);
        Assert.True(sledTova.Dnevnik >= dnevnikPredi);
        Assert.True(sledTova.ImaIztrit);
    }

    // --- „Парола“ от панела (решение 7) -------------------------------------

    [Fact]
    public async Task Vrazka_za_parola_se_prashta_na_profil_s_parola()
    {
        var (_, imeyl) = await NovKlientAsync();
        var id = await IdAsync(imeyl);
        var admin = await AdminAsync();

        var predi = await BroyPismaAsync(imeyl);

        using var otgovor = await admin.PostAsync($"/api/users/{id}/send-password-reset", null);

        Assert.Equal(HttpStatusCode.NoContent, otgovor.StatusCode);
        Assert.Equal(predi + 1, await BroyPismaAsync(imeyl));

        var imaZapis = await _fabrika.VBazataAsync(baza =>
            baza.AuditLogs.AsNoTracking().AnyAsync(red =>
                red.Action == AuditActions.UserPasswordResetSent
                && red.EntityId == id.ToString()));

        Assert.True(imaZapis);
    }

    [Fact]
    public async Task Vrazka_za_parola_kam_pokanen_bez_parola_dava_409()
    {
        var admin = await AdminAsync();

        using var pokana = await admin.PostAsJsonAsync("/api/users", new
        {
            email = $"pokanen-{Guid.CreateVersion7():N}@pero.bg",
            role = Roles.Editor,
        });

        pokana.EnsureSuccessStatusCode();

        var pokanen = await pokana.Content.ReadFromJsonAsync<PotrebitelDetailTyalo>();

        using var otgovor = await admin.PostAsync(
            $"/api/users/{pokanen!.Id}/send-password-reset", null);

        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("users.no_password", (await otgovor.ProblemAsync())?.Code);
    }

    // --- Адресите за панела (само четене) -----------------------------------

    [Fact]
    public async Task Adresite_na_klient_se_vizhdat_s_firmenite_poleta()
    {
        var (klient, imeyl) = await NovKlientAsync();
        var id = await IdAsync(imeyl);

        using var adres = await klient.PostAsJsonAsync("/api/account/addresses", new
        {
            label = "Офис",
            recipientName = "Иван Иванов",
            phone = "0888123456",
            country = "България",
            city = "София",
            postalCode = "1000",
            line1 = "бул. Витоша 1",
            isCompany = true,
            companyName = "Перо ЕООД",
            companyRegistrationNumber = "123456789",
            companyVatNumber = "BG123456789",
            companyResponsiblePerson = "Иван Иванов",
        });

        adres.EnsureSuccessStatusCode();

        var admin = await AdminAsync();

        using var otgovor = await admin.GetAsync($"/api/users/{id}/addresses");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var adresi = await otgovor.Content.ReadFromJsonAsync<AdresTyalo[]>();

        Assert.NotNull(adresi);
        var edinstven = Assert.Single(adresi!);
        Assert.Equal("Перо ЕООД", edinstven.CompanyName);
        Assert.Equal("123456789", edinstven.CompanyRegistrationNumber);
        Assert.Equal("BG123456789", edinstven.CompanyVatNumber);
        Assert.Equal("Иван Иванов", edinstven.CompanyResponsiblePerson);
    }

    [Fact]
    public async Task Adresite_na_nesashtestvuvasht_profil_davat_404()
    {
        var admin = await AdminAsync();

        using var otgovor = await admin.GetAsync($"/api/users/{Guid.NewGuid()}/addresses");

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
    }

    // --- Смяна на собственото потребителско име (решение 5) -----------------

    [Fact]
    public async Task Smyanata_na_sobstvenoto_ime_raboti_i_vliza_v_odita()
    {
        var (klient, imeyl) = await NovKlientAsync();
        var novoIme = $"novo-{Guid.CreateVersion7():N}"[..20];

        using var otgovor = await klient.PutAsJsonAsync(
            "/api/account/username", new { username = novoIme });

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        // Входът с новото име работи веднага.
        var nov = await _fabrika.KlientAsync();

        using var vhod = await nov.PostAsJsonAsync(
            "/api/auth/login", new { email = novoIme, password = KlientskaParola });

        Assert.Equal(HttpStatusCode.OK, vhod.StatusCode);

        var imaZapis = await _fabrika.VBazataAsync(baza =>
            baza.AuditLogs.AsNoTracking().AnyAsync(red =>
                red.Action == AuditActions.UserUsernameChanged && red.UserEmail == imeyl));

        Assert.True(imaZapis);
    }

    [Fact]
    public async Task Zaeto_ime_pri_smyana_se_otkazva()
    {
        var (klient, _) = await NovKlientAsync();

        // „admin“ е на администратора от сееда.
        using var otgovor = await klient.PutAsJsonAsync(
            "/api/account/username", new { username = "admin" });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("account.username_taken", (await otgovor.ProblemAsync())?.Code);
    }

    /// <summary>Потребителското име НЕ е в заявката за редакция от админ.</summary>
    [Fact]
    public async Task Adminat_ne_moje_da_smeni_chuzhdo_ime_prez_redakciyata()
    {
        var (_, imeyl) = await NovKlientAsync();
        var id = await IdAsync(imeyl);
        var admin = await AdminAsync();

        var predi = await PotrebitelskoImeAsync(imeyl);

        // Полето се праща, но заявката няма такова — сървърът го подминава.
        using var otgovor = await admin.PutAsJsonAsync($"/api/users/{id}", new
        {
            firstName = "Иван",
            lastName = "Иванов",
            role = Roles.Customer,
            username = "prevzeto-ime",
        });

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Equal(predi, await PotrebitelskoImeAsync(imeyl));
    }

    // --- Помощници ---------------------------------------------------------

    private async Task<(HttpClient Klient, string Imeyl)> NovKlientAsync()
    {
        var imeyl = $"zadacha-{Guid.CreateVersion7():N}@pero.bg";
        var klient = await _fabrika.KlientAsync();

        using var registraciya = await klient.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = imeyl,
                password = KlientskaParola,
                firstName = "Иван",
                lastName = "Иванов",
                username = $"zadacha-{Guid.CreateVersion7():N}"[..30],
                acceptTerms = true,
                acceptPrivacy = true,
            });

        registraciya.EnsureSuccessStatusCode();

        var tyalo = (await registraciya.Content.ReadFromJsonAsync<VhodTyalo>())!;

        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tyalo.AccessToken);

        return (klient, imeyl);
    }

    private async Task<HttpClient> AdminAsync()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        klient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", sesiya.AccessToken);

        return klient;
    }

    private Task<Guid> IdAsync(string imeyl) =>
        _fabrika.VBazataAsync(baza =>
            baza.Users.AsNoTracking()
                .Where(user => user.Email == imeyl)
                .Select(user => user.Id)
                .FirstAsync());

    private Task<string?> PotrebitelskoImeAsync(string imeyl) =>
        _fabrika.VBazataAsync(baza =>
            baza.Users.AsNoTracking()
                .Where(user => user.Email == imeyl)
                .Select(user => user.UserName)
                .FirstAsync());

    private Task<int> BroyPismaAsync(string imeyl) =>
        _fabrika.VBazataAsync(baza =>
            baza.EmailOutbox.AsNoTracking().CountAsync(red => red.To == imeyl));

    private static string SetCookieRed(HttpResponseMessage otgovor)
    {
        Assert.True(otgovor.Headers.TryGetValues("Set-Cookie", out var stoynosti));

        var nachalo = PeroApiFactory.RefreshCookieIme + "=";

        var red = stoynosti!.FirstOrDefault(
            stoynost => stoynost.StartsWith(nachalo, StringComparison.Ordinal));

        Assert.NotNull(red);

        return red!;
    }

    private sealed record BroyachiTyalo(int Total, BroyachRolya[] Roles);

    private sealed record BroyachRolya(string Role, int Count);

    private sealed record AdresTyalo(
        Guid Id,
        string Label,
        string RecipientName,
        string Phone,
        string City,
        string Line1,
        bool IsCompany,
        string? CompanyName,
        string? CompanyRegistrationNumber,
        string? CompanyVatNumber,
        string? CompanyResponsiblePerson);
}
