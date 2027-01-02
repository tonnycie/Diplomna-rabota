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

/// <summary>
/// Регистрация от витрината и потвърждение на имейла (Етап 9.2).
///
/// Половината от механизма съществува от Етап 1 — вход, ротация на токена,
/// опашка за имейли, дневник. Тук се проверява онова, което е НОВО: че
/// профилът получава клиентска роля, че заетият имейл не се казва на непознат,
/// че входът работи без потвърждение (Р85) и че прагът за „изпрати пак“ пази
/// чужда пощенска кутия.
/// </summary>
[Collection(ApiCollection.Ime)]
public class RegisterTests
{
    private const string KlientskaParola = "Klientska-Parola-1";

    private readonly PeroApiFactory _fabrika;

    public RegisterTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Registraciyata_sazdava_klient_i_prashta_pismo()
    {
        var imeyl = NovImeyl();

        using var otgovor = await RegistriraySeAsync(imeyl);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var roli = await RoliAsync(imeyl);

        Assert.Equal([Roles.Customer], roli);

        var pismo = await PismoAsync(imeyl);

        Assert.NotNull(pismo);
        Assert.Contains("potvardi-imeyl", pismo!.Value.Html, StringComparison.Ordinal);
        Assert.NotNull(TokenOt(pismo.Value.Html));
    }

    /// <summary>
    /// Критерий 5 и Р85: клиентът влиза ВЕДНАГА, преди да е потвърдил имейла.
    /// Регистрация, която завършва с екран „провери си пощата“, губи човека
    /// между две форми.
    /// </summary>
    [Fact]
    public async Task Registraciyata_vrashta_token_i_bez_potvarden_imeyl()
    {
        var imeyl = NovImeyl();

        using var otgovor = await RegistriraySeAsync(imeyl);
        var tyalo = await otgovor.Content.ReadFromJsonAsync<VhodTyalo>();

        Assert.NotNull(tyalo);
        Assert.False(string.IsNullOrWhiteSpace(tyalo!.AccessToken));
        Assert.Equal(imeyl, tyalo.User.Email);
        Assert.Equal([Roles.Customer], tyalo.User.Roles);

        Assert.False(await ImeylatEPotvardenAsync(imeyl));
    }

    /// <summary>
    /// Критерий 2: заетият имейл НЕ се казва. Иначе формата за регистрация
    /// става справочник кои имейли имат профил — същата грешка, която формата
    /// за вход избягва от Етап 1.
    ///
    /// Писмо „някой опита с твоя имейл“ също не се праща: то е покана да се
    /// проверява кой има профил, с чужда поща за мишена.
    /// </summary>
    [Fact]
    public async Task Zaetiyat_imeyl_ne_se_kazva_i_ne_prashta_pismo()
    {
        var imeyl = NovImeyl();

        using var parva = await RegistriraySeAsync(imeyl);
        Assert.Equal(HttpStatusCode.OK, parva.StatusCode);

        var predi = await BroyPismaAsync(imeyl);

        using var vtora = await RegistriraySeAsync(imeyl);

        Assert.Equal(HttpStatusCode.BadRequest, vtora.StatusCode);
        Assert.Equal("auth.register_failed", await KodAsync(vtora));

        // Същият отказ, какъвто дава и невалидна заявка: нищо в текста не
        // казва, че имейлът съществува.
        Assert.Equal(predi, await BroyPismaAsync(imeyl));

        // Истината обаче влиза в дневника — там тя е нужна.
        Assert.True(await ImaZapisAsync(AuditActions.CustomerRegisterRejected, imeyl));
    }

    [Fact]
    public async Task Slabata_parola_poluchava_istinskoto_sabshtenie()
    {
        var imeyl = NovImeyl();

        using var otgovor = await RegistriraySeAsync(imeyl, "kratka");

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        // Слабата парола не казва нищо за чужд профил, затова тук отказът е
        // истинският — човекът трябва да знае какво да поправи. Валидаторът
        // хваща дължината преди Identity, значи кодът е `validation_failed`.
        var kod = await KodAsync(otgovor);

        Assert.True(
            kod is "validation_failed" or "auth.weak_password",
            $"Неочакван код: {kod}");
    }

    [Fact]
    public async Task Vrazkata_ot_pismoto_potvarzhdava_imeyla()
    {
        var imeyl = NovImeyl();

        await RegistriraySeAsync(imeyl);

        var token = await TokenAsync(imeyl);
        var klient = await _fabrika.KlientAsync();

        using var potvarzhdenie = await klient.PostAsJsonAsync(
            "/api/auth/confirm-email", new { email = imeyl, token });

        Assert.Equal(HttpStatusCode.NoContent, potvarzhdenie.StatusCode);
        Assert.True(await ImeylatEPotvardenAsync(imeyl));
        Assert.True(await ImaZapisAsync(AuditActions.EmailConfirmed, imeyl));
    }

    /// <summary>
    /// Критерий 3, втората половина: втори път върху вече потвърден имейл не е
    /// грешка на човека — той е натиснал връзката и от телефона си. Отговорът
    /// е успех, защото състоянието, което иска, вече е налице.
    /// </summary>
    [Fact]
    public async Task Vtoroto_potvarzhdenie_ne_e_otkaz()
    {
        var imeyl = NovImeyl();

        await RegistriraySeAsync(imeyl);

        var token = await TokenAsync(imeyl);
        var klient = await _fabrika.KlientAsync();

        using var parvo = await klient.PostAsJsonAsync(
            "/api/auth/confirm-email", new { email = imeyl, token });
        using var vtoro = await klient.PostAsJsonAsync(
            "/api/auth/confirm-email", new { email = imeyl, token });

        Assert.Equal(HttpStatusCode.NoContent, parvo.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, vtoro.StatusCode);
    }

    [Fact]
    public async Task Izmislen_token_ne_potvarzhdava()
    {
        var imeyl = NovImeyl();

        await RegistriraySeAsync(imeyl);

        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/auth/confirm-email", new { email = imeyl, token = "nyama-takav-token" });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("auth.invalid_confirmation", await KodAsync(otgovor));
        Assert.False(await ImeylatEPotvardenAsync(imeyl));
        Assert.True(await ImaZapisAsync(AuditActions.EmailConfirmationFailed, imeyl));
    }

    /// <summary>
    /// Непознатият имейл дава същия отказ като невалидния токен: иначе
    /// крайната точка за потвърждение става справочник кои имейли имат профил.
    /// </summary>
    [Fact]
    public async Task Nepoznatiyat_imeyl_dava_sashtiya_otkaz()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/auth/confirm-email",
            new { email = NovImeyl(), token = "nyama-takav-token" });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("auth.invalid_confirmation", await KodAsync(otgovor));
    }

    /// <summary>
    /// Критерий 4: прагът пази чужди пощенски кутии. Бутонът „изпрати пак“ не
    /// иска нищо освен влязъл профил, а имейлът може да е на друг човек.
    /// </summary>
    [Fact]
    public async Task Izprati_pak_predi_praga_se_otkazva()
    {
        var imeyl = NovImeyl();

        using var registraciya = await RegistriraySeAsync(imeyl);
        var tyalo = await registraciya.Content.ReadFromJsonAsync<VhodTyalo>();

        var klient = await _fabrika.KlientAsync();
        klient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tyalo!.AccessToken);

        var predi = await BroyPismaAsync(imeyl);

        using var otgovor = await klient.PostAsync("/api/auth/resend-confirmation", null);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Equal("auth.confirmation_too_soon", await KodAsync(otgovor));
        Assert.Equal(predi, await BroyPismaAsync(imeyl));
    }

    [Fact]
    public async Task Izprati_pak_bez_vhod_ne_raboti()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsync("/api/auth/resend-confirmation", null);

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
    }

    /// <summary>
    /// Критерий 6: клиентският токен не отваря нито една админска крайна
    /// точка. Това е най-важната проверка на етапа — ролята „Клиент“ се
    /// появява в токена и всяко `[Authorize]` без политика става достъпно за
    /// нея.
    /// </summary>
    [Fact]
    public async Task Klientskiyat_token_ne_otvarya_admiskite_tochki()
    {
        var imeyl = NovImeyl();

        using var registraciya = await RegistriraySeAsync(imeyl);
        var tyalo = await registraciya.Content.ReadFromJsonAsync<VhodTyalo>();

        var klient = await _fabrika.KlientAsync();
        klient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tyalo!.AccessToken);

        foreach (var adres in new[]
                 {
                     "/api/users",
                     "/api/audit",
                     "/api/products",
                     "/api/categories",
                     "/api/media",
                     "/api/seo/settings",
                     "/api/redirects",
                 })
        {
            using var otgovor = await klient.GetAsync(adres);

            Assert.True(
                otgovor.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized,
                $"{adres} върна {(int)otgovor.StatusCode}, а клиентът няма работа там.");
        }
    }

    /// <summary>
    /// Клиентът няма нито една политика, значи `permissions` връща празен
    /// списък — панелът вече не показва нищо без права, затова отделна
    /// проверка там не трябва.
    /// </summary>
    [Fact]
    public async Task Klientat_nyama_nito_edna_politika()
    {
        var imeyl = NovImeyl();

        using var registraciya = await RegistriraySeAsync(imeyl);
        var tyalo = await registraciya.Content.ReadFromJsonAsync<VhodTyalo>();

        var klient = await _fabrika.KlientAsync();
        klient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tyalo!.AccessToken);

        using var otgovor = await klient.GetAsync("/api/auth/permissions");

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var prava = await otgovor.Content.ReadFromJsonAsync<PravaTyalo>();

        Assert.NotNull(prava);
        Assert.Empty(prava!.Policies);
    }

    /// <summary>
    /// Клиентът може да влезе и по нормалния път — една крайна точка за двете
    /// зони (Р88), един път за ротацията на токена.
    /// </summary>
    [Fact]
    public async Task Klientat_vliza_prez_sashtata_tochka_kato_sluzhitelite()
    {
        var imeyl = NovImeyl();

        await RegistriraySeAsync(imeyl);

        var klient = await _fabrika.KlientAsync();

        using var vhod = await klient.PostAsJsonAsync(
            "/api/auth/login", new { email = imeyl, password = KlientskaParola });

        Assert.Equal(HttpStatusCode.OK, vhod.StatusCode);
    }

    /// <summary>
    /// Клиент, забравил паролата си, получава връзка към ВИТРИНАТА, не към
    /// административния панел. До Етап 9 всяка връзка водеше в панела, защото
    /// профил се създаваше само с покана.
    /// </summary>
    [Fact]
    public async Task Zabravena_parola_na_klient_vodi_kam_vitrinata()
    {
        var imeyl = NovImeyl();

        await RegistriraySeAsync(imeyl);

        var klient = await _fabrika.KlientAsync();

        using var zayavka = await klient.PostAsJsonAsync(
            "/api/auth/forgot-password", new { email = imeyl });

        Assert.Equal(HttpStatusCode.NoContent, zayavka.StatusCode);

        var pismo = await PismoAsync(imeyl);

        Assert.NotNull(pismo);
        Assert.Contains("5173", pismo!.Value.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("5174", pismo.Value.Html, StringComparison.Ordinal);
    }

    /// <summary>
    /// А служителят продължава да получава връзка към панела: зоната зависи от
    /// ролята, не от крайната точка.
    /// </summary>
    [Fact]
    public async Task Zabravena_parola_na_sluzhitel_vodi_kam_panela()
    {
        var klient = await _fabrika.KlientAsync();

        using var zayavka = await klient.PostAsJsonAsync(
            "/api/auth/forgot-password", new { email = PeroApiFactory.AdminImeyl });

        Assert.Equal(HttpStatusCode.NoContent, zayavka.StatusCode);

        var pismo = await PismoAsync(PeroApiFactory.AdminImeyl);

        Assert.NotNull(pismo);
        Assert.Contains("5174", pismo!.Value.Html, StringComparison.Ordinal);
    }

    // --- Задача „Потребители“: съгласията и потребителското име -------------

    /// <summary>
    /// Критерий 6: без което и да е от задължителните полета/отметки — 400 с
    /// полева грешка на български.
    /// </summary>
    [Fact]
    public async Task Bez_otmetkite_registraciyata_dava_polevi_greshki()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = NovImeyl(),
                password = KlientskaParola,
                firstName = "Иван",
                lastName = "Иванов",
                username = NovoPotrebitelskoIme(),
                acceptTerms = false,
                acceptPrivacy = false,
            });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>();

        Assert.NotNull(problem?.Errors);
        Assert.Contains("AcceptTerms", problem!.Errors!.Keys);
        Assert.Contains("AcceptPrivacy", problem.Errors.Keys);
        Assert.Contains("условия", problem.Errors["AcceptTerms"][0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Bez_ime_familiya_ili_potrebitelsko_ime_dava_polevi_greshki()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = NovImeyl(),
                password = KlientskaParola,
                acceptTerms = true,
                acceptPrivacy = true,
            });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>();

        Assert.NotNull(problem?.Errors);
        Assert.Contains("FirstName", problem!.Errors!.Keys);
        Assert.Contains("LastName", problem.Errors.Keys);
        Assert.Contains("Username", problem.Errors.Keys);
    }

    /// <summary>Съгласията се записват с датата и часа на регистрацията.</summary>
    [Fact]
    public async Task Saglasiyata_se_zapisvat_s_chas_i_byuletinat_po_otmetkata()
    {
        var imeyl = NovImeyl();

        using var otgovor = await RegistriraySeAsync(imeyl);

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var profil = await _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .Users
                .AsNoTracking()
                .Where(user => user.Email == imeyl)
                .Select(user => new
                {
                    user.TermsAcceptedAt,
                    user.PrivacyAcceptedAt,
                    user.NewsletterSubscribed,
                })
                .FirstAsync());

        Assert.NotNull(profil.TermsAcceptedAt);
        Assert.NotNull(profil.PrivacyAcceptedAt);
        Assert.Equal(profil.TermsAcceptedAt, profil.PrivacyAcceptedAt);
        Assert.True(profil.NewsletterSubscribed);
    }

    /// <summary>
    /// Заетото потребителско име е ПОЛЕВА грешка — нарочно различно от
    /// неутралния отказ за зает имейл: без нея формата е неизползваема, а
    /// имената и без това са публични.
    /// </summary>
    [Fact]
    public async Task Zaeto_potrebitelsko_ime_dava_poleva_greshka()
    {
        var ime = NovoPotrebitelskoIme();

        using var parva = await RegistriraySeAsync(NovImeyl(), ime: ime);
        Assert.Equal(HttpStatusCode.OK, parva.StatusCode);

        using var vtora = await RegistriraySeAsync(NovImeyl(), ime: ime);

        Assert.Equal(HttpStatusCode.BadRequest, vtora.StatusCode);

        var problem = await vtora.Content.ReadFromJsonAsync<ProblemTyalo>();

        Assert.Equal("auth.username_taken", problem?.Code);
        Assert.NotNull(problem?.Errors);
        Assert.Contains("Username", problem!.Errors!.Keys);
    }

    /// <summary>Главни букви и @ не минават (решение 5).</summary>
    [Theory]
    [InlineData("Ivan")]
    [InlineData("ivan@pero")]
    [InlineData("iv")]
    public async Task Nevalidno_potrebitelsko_ime_se_otkazva(string ime)
    {
        using var otgovor = await RegistriraySeAsync(NovImeyl(), ime: ime);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>();

        Assert.NotNull(problem?.Errors);
        Assert.Contains("Username", problem!.Errors!.Keys);
    }

    // --- Помощници ---------------------------------------------------------

    private async Task<HttpResponseMessage> RegistriraySeAsync(
        string imeyl,
        string parola = KlientskaParola,
        string? ime = null)
    {
        var klient = await _fabrika.KlientAsync();

        // Пълната валидна заявка от задача „Потребители“ (решение 10):
        // име, фамилия, потребителско име и двете задължителни отметки.
        return await klient.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = imeyl,
                password = parola,
                firstName = "Иван",
                lastName = "Иванов",
                username = ime ?? NovoPotrebitelskoIme(),
                acceptTerms = true,
                acceptPrivacy = true,
                newsletter = true,
            });
    }

    private static string NovImeyl() => $"klient-{Guid.CreateVersion7():N}@pero.bg";

    /// <summary>Уникално валидно име: 30 знака, малки букви и цифри.</summary>
    private static string NovoPotrebitelskoIme() =>
        $"klient-{Guid.CreateVersion7():N}"[..30];

    private static async Task<string?> KodAsync(HttpResponseMessage otgovor)
    {
        var problem = await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>();

        return problem?.Code;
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

    private async Task<string> TokenAsync(string imeyl)
    {
        var pismo = await PismoAsync(imeyl)
            ?? throw new InvalidOperationException($"Няма писмо до {imeyl}.");

        return TokenOt(pismo.Html)
            ?? throw new InvalidOperationException("В писмото няма токен.");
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

    private Task<bool> ImaZapisAsync(string deystvie, string imeyl) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .AuditLogs
                .AsNoTracking()
                .AnyAsync(red => red.Action == deystvie && red.UserEmail == imeyl));

    private sealed record ProblemTyalo(
        string? Code,
        string? Title,
        Dictionary<string, string[]>? Errors);

    private sealed record PravaTyalo(string[] Policies);

    private sealed record VhodTyalo(string AccessToken, VhodPotrebitel User);

    private sealed record VhodPotrebitel(string Email, string[] Roles);
}
