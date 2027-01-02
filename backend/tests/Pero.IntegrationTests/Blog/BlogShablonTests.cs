using System.Net;
using Pero.Domain.Seo;
using Pero.IntegrationTests.Infrastructure;
using static Pero.IntegrationTests.Infrastructure.BlogPomoshtnitsi;

namespace Pero.IntegrationTests.Blog;

public sealed record ShablonTyalo(Guid Id, string Slug, string Template, string ContentHtml);

public sealed record StatiyaSShablonTyalo(string Title, string Template);

/// <summary>
/// „Шаблон“ на публикацията (довършване на блога, Етап 3; решение 2):
/// „Стандартен“ с лентата вдясно и „Широк“ без нея.
/// </summary>
[Collection(ApiCollection.Ime)]
public class BlogShablonTests
{
    private readonly PeroApiFactory _fabrika;

    public BlogShablonTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    private static async Task<HttpResponseMessage> SazdaiAsync(HttpClient klient, string token, string zaglavie, string? shablon, bool publikuvay = false) =>
        await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/posts", token, new
        {
            title = zaglavie,
            contentHtml = "<p>Текст на статията.</p>",
            template = shablon,
            publish = publikuvay,
        });

    private static async Task<HttpResponseMessage> PromeniAsync(HttpClient klient, string token, ShablonTyalo zapis, string? shablon) =>
        await klient.IzpratiAsync(HttpMethod.Put, $"/api/blog/posts/{zapis.Id}", token, new
        {
            title = "Променена " + zapis.Slug,
            slug = zapis.Slug,
            contentHtml = zapis.ContentHtml,
            template = shablon,
        });

    [Fact]
    public async Task Lipsvasht_pri_sazdavane_e_standarten_a_pri_promyana_ne_se_smenya()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);

        var bez = await (await SazdaiAsync(redaktor, token, "Без шаблон " + Duma(), null)).OkAsync<ShablonTyalo>(HttpStatusCode.Created);
        var shiroka = await (await SazdaiAsync(redaktor, token, "Широка " + Duma(), "Wide")).OkAsync<ShablonTyalo>(HttpStatusCode.Created);

        Assert.Equal("Standard", bez.Template);
        Assert.Equal("Wide", shiroka.Template);

        // Промяна без шаблон — остава; с шаблон — сменя се.
        var sled = await (await PromeniAsync(redaktor, token, shiroka, null)).OkAsync<ShablonTyalo>();

        Assert.Equal("Wide", sled.Template);

        var obratno = await (await PromeniAsync(redaktor, token, sled, "Standard")).OkAsync<ShablonTyalo>();

        Assert.Equal("Standard", obratno.Template);

        var procheten = await (await redaktor.IzpratiAsync(HttpMethod.Get, $"/api/blog/posts/{obratno.Id}", token)).OkAsync<ShablonTyalo>();

        Assert.Equal("Standard", procheten.Template);
    }

    [Theory]
    [InlineData("Narrow")]
    [InlineData("wide")]
    [InlineData("1")]
    [InlineData("")]
    public async Task Nepoznat_e_400_po_pole_template(string shablon)
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);

        using var sazdavane = await SazdaiAsync(redaktor, token, "Лош шаблон " + Duma(), shablon);

        Assert.Equal(HttpStatusCode.BadRequest, sazdavane.StatusCode);
        Assert.True((await sazdavane.ProblemAsync())?.Errors?.ContainsKey("Template"));

        var zapis = await (await SazdaiAsync(redaktor, token, "Добър шаблон " + Duma(), "Wide")).OkAsync<ShablonTyalo>(HttpStatusCode.Created);

        using var promyana = await PromeniAsync(redaktor, token, zapis, shablon);

        Assert.Equal(HttpStatusCode.BadRequest, promyana.StatusCode);
        Assert.True((await promyana.ProblemAsync())?.Errors?.ContainsKey("Template"));

        var sled = await (await redaktor.IzpratiAsync(HttpMethod.Get, $"/api/blog/posts/{zapis.Id}", token)).OkAsync<ShablonTyalo>();

        Assert.Equal("Wide", sled.Template);
    }

    /// <summary>
    /// Магазинът: шаблонът идва със статията; широката няма лента и в сървърния
    /// HTML, стандартната — както досега.
    /// </summary>
    [Fact]
    public async Task Shirokata_e_bez_lenta_i_na_sarvara()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var anon = await _fabrika.KlientAsync();
        var duma = Duma();

        var standartna = await (await SazdaiAsync(redaktor, token, $"Стандартна {duma}", null, publikuvay: true)).OkAsync<ShablonTyalo>(HttpStatusCode.Created);
        var shiroka = await (await SazdaiAsync(redaktor, token, $"Широка {duma}", "Wide", publikuvay: true)).OkAsync<ShablonTyalo>(HttpStatusCode.Created);

        var apiStandartna = await (await anon.IzpratiAsync(HttpMethod.Get, "/api/blog/articles/" + standartna.Slug, null)).OkAsync<StatiyaSShablonTyalo>();
        var apiShiroka = await (await anon.IzpratiAsync(HttpMethod.Get, "/api/blog/articles/" + shiroka.Slug, null)).OkAsync<StatiyaSShablonTyalo>();

        Assert.Equal("Standard", apiStandartna.Template);
        Assert.Equal("Wide", apiShiroka.Template);

        using var stranicaStandartna = await anon.IzpratiAsync(HttpMethod.Get, PublicPaths.BlogPost(standartna.Slug), null);
        using var stranicaShiroka = await anon.IzpratiAsync(HttpMethod.Get, PublicPaths.BlogPost(shiroka.Slug), null);
        var htmlStandartna = await stranicaStandartna.Content.ReadAsStringAsync();
        var htmlShiroka = await stranicaShiroka.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, stranicaShiroka.StatusCode);
        Assert.Contains("Търсене в блога", htmlStandartna);
        Assert.Contains("Най-нови", htmlStandartna);
        Assert.DoesNotContain("Търсене в блога", htmlShiroka);
        Assert.DoesNotContain("Най-нови", htmlShiroka);
        Assert.Contains("Текст на статията.", htmlShiroka);
    }
}
