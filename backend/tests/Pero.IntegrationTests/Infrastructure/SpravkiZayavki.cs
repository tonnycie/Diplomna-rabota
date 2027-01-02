using System.Net;
using System.Net.Http.Json;

namespace Pero.IntegrationTests.Infrastructure;

/// <summary>Общото на тестовете на новите справки: отговор, който трябва да мине, и отказ с код.</summary>
public static class SpravkiZayavki
{
    public static async Task<T> VzemiAsync<T>(this HttpClient klient, string adres)
    {
        using var otgovor = await klient.GetAsync(adres);

        Assert.True(otgovor.StatusCode == HttpStatusCode.OK, $"{adres}: {otgovor.StatusCode} {await otgovor.Content.ReadAsStringAsync()}");

        return (await otgovor.Content.ReadFromJsonAsync<T>())!;
    }

    public static async Task<ProblemTyalo> OtkazAsync(this HttpClient klient, string adres, string kod)
    {
        using var otgovor = await klient.GetAsync(adres);

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);

        var problem = (await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>())!;

        Assert.Equal(kod, problem.Code);

        return problem;
    }
}
