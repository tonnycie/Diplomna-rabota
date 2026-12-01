using System.Net;
using System.Net.Http.Json;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

[Collection(ApiCollection.Ime)]
public class HealthAndErrorsTests
{
    private readonly PeroApiFactory _fabrika;

    public HealthAndErrorsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Health_vrashta_Healthy_i_versiya()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/health");
        var tyalo = await otgovor.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Contains("Healthy", tyalo, StringComparison.Ordinal);
        Assert.Contains("version", tyalo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nepoznat_adres_vrashta_404_s_ProblemDetails_i_traceId()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/nyama-takyv-adres");

        Assert.Equal(HttpStatusCode.NotFound, otgovor.StatusCode);
        Assert.Equal("application/problem+json", otgovor.Content.Headers.ContentType?.MediaType);

        var problem = await otgovor.ProblemAsync();

        // traceId-то е мостът между отговора на клиента и реда в лога.
        Assert.False(string.IsNullOrWhiteSpace(problem?.TraceId));
    }

    [Fact]
    public async Task Neochakvana_greshka_ne_izneya_podrobnosti()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/dev/boom");
        var surovoTyalo = await otgovor.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, otgovor.StatusCode);

        var problem = await otgovor.ProblemAsync();

        Assert.Equal("server_error", problem?.Code);

        // Общо заглавие вместо съобщението на изключението, и нито един ред
        // от стека. Подробностите остават в лога, при traceId-то.
        Assert.Equal("Възникна неочаквана грешка.", problem?.Title);
        Assert.DoesNotContain("at Pero.", surovoTyalo, StringComparison.Ordinal);
        Assert.DoesNotContain("InvalidOperationException", surovoTyalo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Publichnite_nastroyki_sa_dostapni_bez_vhod()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/settings/public");
        var nastroyki = await otgovor.Content.ReadFromJsonAsync<Dictionary<string, string>>();

        Assert.Equal(HttpStatusCode.OK, otgovor.StatusCode);
        Assert.Equal("Перо", nastroyki?.GetValueOrDefault("name"));
    }
}
