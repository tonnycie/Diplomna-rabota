using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Domain.Audit;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

[Collection(ApiCollection.Ime)]
public class PasswordTests
{
    private const string NovaParola = "Nova-Parola-456";

    private readonly PeroApiFactory _fabrika;

    public PasswordTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    // Всеки тест си създава свой потребител. Постоянните петима имат обща
    // парола и една смяна по тях би счупила съседния тест.

    [Fact]
    public async Task Bez_token_smyanata_vrashta_401()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsJsonAsync("/api/auth/change-password", new
        {
            currentPassword = PeroApiFactory.Parola,
            newPassword = NovaParola,
        });

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
    }

    [Fact]
    public async Task Greshna_tekushta_parola_dava_400()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        using var otgovor = await SmeniAsync(klient, sesiya, "Greshna-Parola-000", NovaParola);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.Equal("auth.password_change_failed", problem?.Code);

        // Съобщенията на Identity минават през PeroIdentityErrorDescriber.
        Assert.Equal("Текущата парола е грешна.", problem?.Title);
    }

    [Fact]
    public async Task Nova_parola_ravna_na_tekushtata_dava_400()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        using var otgovor = await SmeniAsync(
            klient, sesiya, PeroApiFactory.Parola, PeroApiFactory.Parola);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("validation_failed", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Slaba_nova_parola_dava_400_s_bolgarsko_soobshtenie()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        // Достатъчно дълга, за да мине валидатора, но без цифра и без знак,
        // който не е буква — тоест отказът идва от Identity.
        using var otgovor = await SmeniAsync(
            klient, sesiya, PeroApiFactory.Parola, "parolaparola");

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var zaglavie = (await otgovor.ProblemAsync())?.Title ?? string.Empty;

        Assert.Contains("цифра", zaglavie, StringComparison.Ordinal);
        Assert.DoesNotContain("Passwords must", zaglavie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Uspeshnata_smyana_smenya_parolata_za_vhod()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        using var smyana = await SmeniAsync(klient, sesiya, PeroApiFactory.Parola, NovaParola);

        Assert.Equal(HttpStatusCode.NoContent, smyana.StatusCode);

        using var sStarata = await klient.PostAsJsonAsync("/api/auth/login",
            new { email = imeyl, password = PeroApiFactory.Parola });

        using var sNovata = await klient.PostAsJsonAsync("/api/auth/login",
            new { email = imeyl, password = NovaParola });

        Assert.Equal(HttpStatusCode.Unauthorized, sStarata.StatusCode);
        Assert.Equal(HttpStatusCode.OK, sNovata.StatusCode);
    }

    [Fact]
    public async Task Smyanata_izhvarlya_drugite_sesii_no_ne_tekushtata()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var klient = await _fabrika.KlientAsync();

        // Две отворени сесии: като два таба или два компютъра.
        var druga = await klient.VlezAsync(imeyl);
        var tekushta = await klient.VlezAsync(imeyl);

        using var smyana = await SmeniAsync(klient, tekushta, PeroApiFactory.Parola, NovaParola);

        Assert.Equal(HttpStatusCode.NoContent, smyana.StatusCode);

        using var drugata = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", druga.RefreshCookie);
        using var otgovorDrugata = await klient.SendAsync(drugata);

        using var tazi = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", tekushta.RefreshCookie);
        using var otgovorTazi = await klient.SendAsync(tazi);

        Assert.Equal(HttpStatusCode.Unauthorized, otgovorDrugata.StatusCode);
        Assert.Equal(HttpStatusCode.OK, otgovorTazi.StatusCode);
    }

    [Fact]
    public async Task Smyanata_prashta_izvestie_i_zapisva_v_dnevnika()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        using var smyana = await SmeniAsync(klient, sesiya, PeroApiFactory.Parola, NovaParola);

        Assert.Equal(HttpStatusCode.NoContent, smyana.StatusCode);

        var pismo = await PismoAsync(imeyl);

        Assert.NotNull(pismo);
        Assert.Contains("сменена", pismo!.Value.Subject, StringComparison.Ordinal);

        // Известието нарочно не носи връзка — писмо за сигурност с бутон
        // учи получателя да натиска бутони в писма за сигурност.
        Assert.DoesNotContain("<a href", pismo.Value.Html, StringComparison.Ordinal);

        Assert.True(await ImaDeystvieAsync(imeyl, AuditActions.PasswordChanged));
    }

    [Fact]
    public async Task Zabravena_parola_prashta_pismo_s_vrazka()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var klient = await _fabrika.KlientAsync();

        using var zayavka = await klient.PostAsJsonAsync("/api/auth/forgot-password",
            new { email = imeyl });

        Assert.Equal(HttpStatusCode.NoContent, zayavka.StatusCode);

        var pismo = await PismoAsync(imeyl);

        Assert.NotNull(pismo);
        Assert.Contains("nova-parola", pismo!.Value.Html, StringComparison.Ordinal);
        Assert.NotNull(TokenOt(pismo.Value.Html));
    }

    [Fact]
    public async Task Zabravena_parola_s_nepoznat_imeyl_dava_sashtiya_otgovor_bez_pismo()
    {
        var izmislen = $"nyama-{Guid.CreateVersion7():N}@pero.bg";
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsJsonAsync("/api/auth/forgot-password",
            new { email = izmislen });

        // Същият 204. Разлика тук би направила формата справочник.
        Assert.Equal(HttpStatusCode.NoContent, otgovor.StatusCode);

        Assert.Null(await PismoAsync(izmislen));
    }

    [Fact]
    public async Task Nulirne_s_token_ot_pismoto_smenya_parolata()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var klient = await _fabrika.KlientAsync();

        var token = await PoiskayTokenAsync(klient, imeyl);

        using var nulirne = await klient.PostAsJsonAsync("/api/auth/reset-password",
            new { email = imeyl, token, newPassword = NovaParola });

        Assert.Equal(HttpStatusCode.NoContent, nulirne.StatusCode);

        using var vhod = await klient.PostAsJsonAsync("/api/auth/login",
            new { email = imeyl, password = NovaParola });

        Assert.Equal(HttpStatusCode.OK, vhod.StatusCode);
        Assert.True(await ImaDeystvieAsync(imeyl, AuditActions.PasswordReset));
    }

    [Fact]
    public async Task Edin_token_ne_raboti_dva_pati()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var klient = await _fabrika.KlientAsync();

        var token = await PoiskayTokenAsync(klient, imeyl);

        using var parvo = await klient.PostAsJsonAsync("/api/auth/reset-password",
            new { email = imeyl, token, newPassword = NovaParola });

        Assert.Equal(HttpStatusCode.NoContent, parvo.StatusCode);

        // Нулирането смени SecurityStamp-а, а токенът е подписан с него.
        using var vtoro = await klient.PostAsJsonAsync("/api/auth/reset-password",
            new { email = imeyl, token, newPassword = "Treta-Parola-789" });

        Assert.Equal(HttpStatusCode.BadRequest, vtoro.StatusCode);
        Assert.Equal("auth.invalid_reset_token", (await vtoro.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Podpraven_token_dava_400_bez_da_kazva_zashto()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsJsonAsync("/api/auth/reset-password",
            new { email = imeyl, token = "izmislen-token", newPassword = NovaParola });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        // Същият код и същото съобщение като при изтекъл и при вече използван
        // токен: разликата помежду им е подсказка за онзи, който опитва.
        Assert.Equal("auth.invalid_reset_token", problem?.Code);
        Assert.Equal("Връзката е невалидна или изтекла. Поискай нова.", problem?.Title);

        Assert.True(await ImaDeystvieAsync(imeyl, AuditActions.PasswordResetFailed));
    }

    [Fact]
    public async Task Nulirneto_izhvarlya_vsichki_sesii()
    {
        var imeyl = await _fabrika.SazdayVremenenAsync();
        var klient = await _fabrika.KlientAsync();

        var sesiya = await klient.VlezAsync(imeyl);
        var token = await PoiskayTokenAsync(klient, imeyl);

        using var nulirne = await klient.PostAsJsonAsync("/api/auth/reset-password",
            new { email = imeyl, token, newPassword = NovaParola });

        Assert.Equal(HttpStatusCode.NoContent, nulirne.StatusCode);

        using var sled = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, "/api/auth/refresh", sesiya.RefreshCookie);
        using var otgovor = await klient.SendAsync(sled);

        // Без изключение за текущата: щом се е стигнало до нулиране, не знаем
        // кой още седи вътре.
        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
    }

    private static Task<HttpResponseMessage> SmeniAsync(
        HttpClient klient,
        Sesiya sesiya,
        string tekushta,
        string nova)
    {
        var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post,
            "/api/auth/change-password",
            sesiya.RefreshCookie,
            sesiya.AccessToken);

        zayavka.Content = JsonContent.Create(new
        {
            currentPassword = tekushta,
            newPassword = nova,
        });

        return klient.SendAsync(zayavka);
    }

    /// <summary>Заявява нова парола и изважда токена от изпратеното писмо.</summary>
    private async Task<string> PoiskayTokenAsync(HttpClient klient, string imeyl)
    {
        using var zayavka = await klient.PostAsJsonAsync("/api/auth/forgot-password",
            new { email = imeyl });

        zayavka.EnsureSuccessStatusCode();

        // След `?? throw` типът вече не е nullable, значи няма .Value.
        var pismo = await PismoAsync(imeyl)
            ?? throw new InvalidOperationException($"Няма писмо до {imeyl}.");

        return TokenOt(pismo.Html)
            ?? throw new InvalidOperationException("В писмото няма токен.");
    }

    /// <summary>
    /// Токенът се вади от самото писмо, а не се генерира наново: така тестът
    /// минава през цялата верига — екраниране в адреса, HTML кодиране,
    /// разкодиране обратно.
    /// </summary>
    private static string? TokenOt(string html)
    {
        var sapostavka = Regex.Match(
            html,
            @"token=([^&""<\s]+)",
            RegexOptions.None,
            TimeSpan.FromSeconds(2));

        if (!sapostavka.Success)
        {
            return null;
        }

        // В HTML-а амперсандът е &amp;, а стойността е и URL екранирана.
        var surovo = sapostavka.Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal);

        return Uri.UnescapeDataString(surovo);
    }

    private Task<(string Subject, string Html)?> PismoAsync(string imeyl) =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();

            var pismo = await baza.EmailOutbox
                .AsNoTracking()
                .Where(red => red.To == imeyl)
                .OrderByDescending(red => red.CreatedAt)
                .ThenByDescending(red => red.Id)
                .Select(red => new { red.Subject, red.HtmlBody })
                .FirstOrDefaultAsync();

            return pismo is null ? null : ((string, string)?)(pismo.Subject, pismo.HtmlBody);
        });

    private Task<bool> ImaDeystvieAsync(string imeyl, string deystvie) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .AuditLogs
                .AsNoTracking()
                .AnyAsync(red => red.UserEmail == imeyl && red.Action == deystvie));
}
