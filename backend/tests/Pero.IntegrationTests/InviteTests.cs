using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Audit;
using Pero.Domain.Common;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

[Collection(ApiCollection.Ime)]
public class InviteTests
{
    private const string PokanenaParola = "Pokanena-Parola-1";

    private readonly PeroApiFactory _fabrika;

    public InviteTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Sazdavaneto_ne_zadava_parola_i_prashta_pokana()
    {
        var imeyl = NovImeyl();

        var detayl = await SazdayAsync(imeyl, Roles.Editor, "Мария", "Иванова");

        // Решение Р9: администраторът никога не вижда паролата.
        Assert.False(detayl.HasPassword);
        Assert.True(detayl.IsActive);
        Assert.Equal(Roles.Editor, detayl.Role);
        Assert.Equal("Мария Иванова", detayl.FullName);

        var pismo = await PismoAsync(imeyl);

        Assert.NotNull(pismo);
        Assert.Contains("dobre-doshli", pismo!.Value.Html, StringComparison.Ordinal);
        Assert.NotNull(TokenOt(pismo.Value.Html));

        // Поканата е изпратена от администратора, който я е направил.
        Assert.Contains(PeroApiFactory.AdminImeyl, pismo.Value.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pokanen_ne_moje_da_vleze_predi_da_zadade_parola()
    {
        var imeyl = NovImeyl();

        await SazdayAsync(imeyl, Roles.Editor);

        var klient = await _fabrika.KlientAsync();

        // Профил без хеш на парола: няма прозорец между създаването и
        // приемането, в който някой друг да го ползва.
        using var vhod = await klient.PostAsJsonAsync("/api/auth/login",
            new { email = imeyl, password = PokanenaParola });

        Assert.Equal(HttpStatusCode.Unauthorized, vhod.StatusCode);
    }

    [Fact]
    public async Task Priemaneto_zadava_parola_potvarzhdava_imeyla_i_pozvolyava_vhod()
    {
        var imeyl = NovImeyl();

        var detayl = await SazdayAsync(imeyl, Roles.Manager);
        var token = await TokenAsync(imeyl);

        using var priemane = await PriemiAsync(imeyl, token, PokanenaParola);

        Assert.Equal(HttpStatusCode.NoContent, priemane.StatusCode);

        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl, PokanenaParola);

        Assert.Contains(Roles.Manager, sesiya.Potrebitel.Roles);

        var sled = await DetaylAsync(detayl.Id);

        Assert.True(sled.HasPassword);
        Assert.Contains(sled.RecentActivity, red => red.Action == AuditActions.InviteAccepted);

        // Връзката е пристигнала на този имейл и човекът я е отворил.
        Assert.True(await ImeylatEPotvardenAsync(imeyl));
    }

    [Fact]
    public async Task Edna_pokana_ne_raboti_dva_pati()
    {
        var imeyl = NovImeyl();

        await SazdayAsync(imeyl, Roles.Editor);
        var token = await TokenAsync(imeyl);

        using var parvo = await PriemiAsync(imeyl, token, PokanenaParola);

        Assert.Equal(HttpStatusCode.NoContent, parvo.StatusCode);

        // Двойна защита: профилът вече има парола, а и токенът носи
        // SecurityStamp-а, който AddPasswordAsync смени.
        using var vtoro = await PriemiAsync(imeyl, token, "Treta-Parola-999");

        Assert.Equal(HttpStatusCode.BadRequest, vtoro.StatusCode);
        Assert.Equal("auth.invalid_invite", (await vtoro.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Podpravena_pokana_dava_400_i_ostavya_sleda()
    {
        var imeyl = NovImeyl();

        var detayl = await SazdayAsync(imeyl, Roles.Editor);

        using var otgovor = await PriemiAsync(imeyl, "izmislen-token", PokanenaParola);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("auth.invalid_invite", (await otgovor.ProblemAsync())?.Code);

        Assert.Contains(
            (await DetaylAsync(detayl.Id)).RecentActivity,
            red => red.Action == AuditActions.InviteFailed);
    }

    [Fact]
    public async Task Pokana_za_nepoznat_imeyl_dava_sashtoto_soobshtenie()
    {
        // Непознат имейл, изключен профил, изтекъл токен и вече приета покана
        // дават един и същ код и един и същ текст.
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsJsonAsync("/api/auth/accept-invite", new
        {
            email = NovImeyl(),
            token = "izmislen-token",
            password = PokanenaParola,
        });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("auth.invalid_invite", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Slaba_parola_pri_priemane_dava_svoe_soobshtenie()
    {
        var imeyl = NovImeyl();

        await SazdayAsync(imeyl, Roles.Editor);
        var token = await TokenAsync(imeyl);

        // Достатъчно дълга за валидатора, но без цифра и без небуквен знак.
        using var otgovor = await PriemiAsync(imeyl, token, "parolaparola");

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        // Слабата парола не казва нищо за чужд профил, затова получава
        // истинското съобщение вместо безличното.
        Assert.Equal("auth.weak_password", problem?.Code);
        Assert.Contains("цифра", problem?.Title ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dubliran_imeyl_dava_400()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await IzprateiSazdavaneAsync(
            klient, sesiya, PeroApiFactory.AdminImeyl, Roles.Editor);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.Equal("users.create_failed", problem?.Code);
        Assert.Contains("Вече има потребител", problem?.Title ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nepoznata_rolya_pri_sazdavane_dava_400()
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await IzprateiSazdavaneAsync(klient, sesiya, NovImeyl(), "Boss");

        // Кодът вече е на услугата, не на валидатора: ролите са редове в
        // базата (решение 8) и само тя знае кои съществуват.
        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("users.unknown_role", (await otgovor.ProblemAsync())?.Code);
    }

    [Theory]
    [InlineData(PeroApiFactory.UpravitelImeyl)]
    [InlineData(PeroApiFactory.RedaktorImeyl)]
    public async Task Samo_administratorat_sazdava_potrebiteli(string imeyl)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        using var otgovor = await IzprateiSazdavaneAsync(klient, sesiya, NovImeyl(), Roles.Editor);

        Assert.Equal(HttpStatusCode.Forbidden, otgovor.StatusCode);
    }

    [Fact]
    public async Task Povtornata_pokana_prashta_novo_pismo()
    {
        var imeyl = NovImeyl();

        var detayl = await SazdayAsync(imeyl, Roles.Editor);

        using var povtorna = await DeystvieAsync(detayl.Id, "resend-invite");

        Assert.Equal(HttpStatusCode.NoContent, povtorna.StatusCode);

        Assert.Equal(2, await BroyPismaAsync(imeyl));

        // И новият токен работи — не е само писмо за успокоение.
        using var priemane = await PriemiAsync(imeyl, await TokenAsync(imeyl), PokanenaParola);

        Assert.Equal(HttpStatusCode.NoContent, priemane.StatusCode);
    }

    [Fact]
    public async Task Povtorna_pokana_na_veche_aktiven_dava_409()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var id = await IdAsync(imeyl);

        using var otgovor = await DeystvieAsync(id, "resend-invite");

        // Профилът вече има парола. Пътят към нова е „Забравена парола“, не
        // втора покана — иначе администраторът може да издаде връзка за
        // достъп до чужд действащ профил.
        Assert.Equal(HttpStatusCode.Conflict, otgovor.StatusCode);
        Assert.Equal("users.already_active", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Spisakat_otlichava_chakashtite_pokana()
    {
        var pokanen = NovImeyl();

        await SazdayAsync(pokanen, Roles.Editor);

        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get,
            $"/api/users?search={Uri.EscapeDataString(pokanen)}",
            accessToken: sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);
        var stranica = await otgovor.Content.ReadFromJsonAsync<PotrebitelStranicaTyalo>();

        // HasPassword e разликата между „чака покана“ и „работи“ — панелът
        // показва двете състояния различно.
        Assert.Single(stranica!.Items);
        Assert.False(stranica.Items[0].HasPassword);
        Assert.True(stranica.Items[0].IsActive);
    }

    private static string NovImeyl() => $"pokanen-{Guid.CreateVersion7():N}@pero.bg";

    private async Task<PotrebitelDetailTyalo> SazdayAsync(
        string imeyl,
        string rolya,
        string? firstName = null,
        string? lastName = null)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await IzprateiSazdavaneAsync(
            klient, sesiya, imeyl, rolya, firstName, lastName);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<PotrebitelDetailTyalo>()
            ?? throw new InvalidOperationException("Създаването не върна тяло.");
    }

    private static Task<HttpResponseMessage> IzprateiSazdavaneAsync(
        HttpClient klient,
        Sesiya sesiya,
        string imeyl,
        string rolya,
        string? firstName = null,
        string? lastName = null)
    {
        var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/users", accessToken: sesiya.AccessToken);

        zayavka.Content = JsonContent.Create(new
        {
            email = imeyl,
            firstName,
            lastName,
            role = rolya,
        });

        return klient.SendAsync(zayavka);
    }

    private async Task<HttpResponseMessage> PriemiAsync(string imeyl, string token, string parola)
    {
        var klient = await _fabrika.KlientAsync();

        return await klient.PostAsJsonAsync("/api/auth/accept-invite", new
        {
            email = imeyl,
            token,
            password = parola,
        });
    }

    private async Task<HttpResponseMessage> DeystvieAsync(Guid id, string deystvie)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, $"/api/users/{id}/{deystvie}", accessToken: sesiya.AccessToken);

        return await klient.SendAsync(zayavka);
    }

    private async Task<PotrebitelDetailTyalo> DetaylAsync(Guid id)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, $"/api/users/{id}", accessToken: sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        return await otgovor.Content.ReadFromJsonAsync<PotrebitelDetailTyalo>()
            ?? throw new InvalidOperationException("Детайлът не върна тяло.");
    }

    /// <summary>
    /// Токенът се вади от самото писмо, а не се генерира наново: така тестът
    /// минава през екранирането в адреса и кодирането в HTML-а.
    /// </summary>
    private async Task<string> TokenAsync(string imeyl)
    {
        var pismo = await PismoAsync(imeyl)
            ?? throw new InvalidOperationException($"Няма покана до {imeyl}.");

        return TokenOt(pismo.Html)
            ?? throw new InvalidOperationException("В поканата няма токен.");
    }

    private static string? TokenOt(string html)
    {
        var sapostavka = Regex.Match(
            html, @"token=([^&""<\s]+)", RegexOptions.None, TimeSpan.FromSeconds(2));

        if (!sapostavka.Success)
        {
            return null;
        }

        var surovo = sapostavka.Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal);

        return Uri.UnescapeDataString(surovo);
    }

    private Task<(string Subject, string Html)?> PismoAsync(string imeyl) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var pismo = await dostavchik.GetRequiredService<PeroDbContext>()
                .EmailOutbox
                .AsNoTracking()
                .Where(red => red.To == imeyl)
                .OrderByDescending(red => red.CreatedAt)
                .ThenByDescending(red => red.Id)
                .Select(red => new { red.Subject, red.HtmlBody })
                .FirstOrDefaultAsync();

            return pismo is null ? null : ((string, string)?)(pismo.Subject, pismo.HtmlBody);
        });

    private Task<int> BroyPismaAsync(string imeyl) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .EmailOutbox
                .AsNoTracking()
                .CountAsync(red => red.To == imeyl));

    private Task<bool> ImeylatEPotvardenAsync(string imeyl) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .Users
                .AsNoTracking()
                .Where(user => user.Email == imeyl)
                .Select(user => user.EmailConfirmed)
                .FirstAsync());

    private Task<Guid> IdAsync(string imeyl) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .Users
                .AsNoTracking()
                .Where(user => user.Email == imeyl)
                .Select(user => user.Id)
                .FirstAsync());
}
