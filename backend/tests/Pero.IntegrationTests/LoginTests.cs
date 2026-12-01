using System.Net;
using System.Net.Http.Json;
using Pero.Domain.Common;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

[Collection(ApiCollection.Ime)]
public class LoginTests
{
    private readonly PeroApiFactory _fabrika;

    public LoginTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Verni_danni_davat_token_rolya_i_zashtitena_biskvitka()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsJsonAsync("/api/auth/login", new
        {
            email = PeroApiFactory.AdminImeyl,
            password = PeroApiFactory.Parola,
        });

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);

        var tyalo = await otgovor.Content.ReadFromJsonAsync<VhodTyalo>();

        Assert.False(string.IsNullOrWhiteSpace(tyalo?.AccessToken));
        Assert.Equal(PeroApiFactory.AdminImeyl, tyalo?.User.Email);
        Assert.Contains(Roles.Administrator, tyalo?.User.Roles ?? []);

        var surovaBiskvitka = otgovor.Headers.GetValues("Set-Cookie")
            .First(red => red.StartsWith(PeroApiFactory.RefreshCookieIme, StringComparison.Ordinal));

        // Трите флага заедно: HttpOnly я крие от JavaScript, Secure я държи
        // извън http, SameSite=Strict я спира при заявка от чужд сайт.
        Assert.Contains("httponly", surovaBiskvitka, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", surovaBiskvitka, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", surovaBiskvitka, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Refresh_tokenat_ne_vliza_v_tyaloto_na_otgovora()
    {
        // Ако влезе и в тялото, HttpOnly бисквитката губи смисъла си:
        // скриптът го прочита от отговора и го запазва където си иска.
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(PeroApiFactory.AdminImeyl);

        using var otgovor = await klient.PostAsJsonAsync("/api/auth/login", new
        {
            email = PeroApiFactory.AdminImeyl,
            password = PeroApiFactory.Parola,
        });

        var surovoTyalo = await otgovor.Content.ReadAsStringAsync();

        Assert.DoesNotContain("refreshToken", surovoTyalo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(sesiya.RefreshCookie, surovoTyalo, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(PeroApiFactory.GreshkaImeyl, "Greshna-Parola-999")]
    [InlineData("nyama@pero.bg", PeroApiFactory.Parola)]
    public async Task Greshna_parola_i_nepoznat_imeyl_davat_edin_i_sasht_otgovor(
        string imeyl,
        string parola)
    {
        // Различен код или различно съобщение би направило формата за вход
        // справочник кои имейли съществуват в системата.
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsJsonAsync("/api/auth/login",
            new { email = imeyl, password = parola });

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
        Assert.Equal("auth.invalid_credentials", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Deaktiviran_potrebitel_ne_moje_da_vleze()
    {
        // Паролата е вярна, профилът е изключен — отговорът пак е същият.
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsJsonAsync("/api/auth/login", new
        {
            email = PeroApiFactory.IzklyuchenImeyl,
            password = PeroApiFactory.Parola,
        });

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
        Assert.Equal("auth.invalid_credentials", (await otgovor.ProblemAsync())?.Code);
    }

    [Fact]
    public async Task Prazni_danni_davat_400_s_greshki_po_pole()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.PostAsJsonAsync("/api/auth/login",
            new { email = "", password = "" });

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();
        var poleta = problem?.Errors?.Keys.ToArray() ?? [];

        Assert.Equal("validation_failed", problem?.Code);
        Assert.Contains("Email", poleta);
        Assert.Contains("Password", poleta);
    }
}
