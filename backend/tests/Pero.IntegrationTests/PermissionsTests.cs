using System.Net;
using System.Net.Http.Json;
using Pero.Domain.Common;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

[Collection(ApiCollection.Ime)]
public class PermissionsTests
{
    private readonly PeroApiFactory _fabrika;

    public PermissionsTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Bez_token_vrashta_401()
    {
        var klient = await _fabrika.KlientAsync();

        using var otgovor = await klient.GetAsync("/api/auth/permissions");

        Assert.Equal(HttpStatusCode.Unauthorized, otgovor.StatusCode);
    }

    [Fact]
    public async Task Administratorat_poluchava_vsichki_politiki()
    {
        var politiki = await PolitikiAsync(PeroApiFactory.AdminImeyl);

        Assert.Equal(Policies.All.Length, politiki.Length);
        Assert.All(Policies.All, politika => Assert.Contains(politika, politiki));
    }

    [Fact]
    public async Task Upravitelyat_poluchava_katalog_porachki_i_sluzhitel()
    {
        var politiki = await PolitikiAsync(PeroApiFactory.UpravitelImeyl);

        Assert.Contains(Policies.Catalog, politiki);
        Assert.Contains(Policies.Orders, politiki);
        Assert.Contains(Policies.Staff, politiki);
        Assert.DoesNotContain(Policies.Admin, politiki);
        Assert.DoesNotContain(Policies.Content, politiki);
    }

    [Fact]
    public async Task Redaktorat_poluchava_sadarzhanie_i_sluzhitel()
    {
        var politiki = await PolitikiAsync(PeroApiFactory.RedaktorImeyl);

        // Изброено изрично, а не преброено: „точно две“ пада при всяка нова
        // политика, без да е открило грешка, а точно тази грешка — тиха
        // промяна в правата на редактора — трябва да се вижда.
        Assert.Contains(Policies.Content, politiki);
        Assert.Contains(Policies.Staff, politiki);
        Assert.DoesNotContain(Policies.Admin, politiki);
        Assert.DoesNotContain(Policies.Catalog, politiki);
        Assert.DoesNotContain(Policies.Orders, politiki);
    }

    private async Task<string[]> PolitikiAsync(string imeyl)
    {
        var klient = await _fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Get, "/api/auth/permissions", accessToken: sesiya.AccessToken);

        using var otgovor = await klient.SendAsync(zayavka);

        otgovor.EnsureSuccessStatusCode();

        var tyalo = await otgovor.Content.ReadFromJsonAsync<PermissionsTyalo>();

        return tyalo?.Policies ?? [];
    }
}
