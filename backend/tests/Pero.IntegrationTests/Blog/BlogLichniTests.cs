using System.Net;
using Pero.Domain.Seo;
using Pero.IntegrationTests.Infrastructure;
using static Pero.IntegrationTests.Infrastructure.BlogPomoshtnitsi;

namespace Pero.IntegrationTests.Blog;

/// <summary>
/// „Лична“ публикация (довършване на блога, 2.2; решение 1): вижда се само в
/// панела. В магазина я няма никъде — нито в списъка, нито на адреса си, дори
/// за влязъл служител.
/// </summary>
[Collection(ApiCollection.Ime)]
public class BlogLichniTests
{
    private readonly PeroApiFactory _fabrika;

    public BlogLichniTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    private async Task<HttpResponseMessage> VzemiAsync(string pat, string? token = null)
    {
        var klient = await _fabrika.KlientAsync();

        return await klient.IzpratiAsync(HttpMethod.Get, pat, token);
    }

    // --- Панелът ----------------------------------------------------------------

    [Fact]
    public async Task Broyachat_i_filtarat()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var duma = Duma();
        var lichna = await SazdayAsync(redaktor, token, $"Лична {duma}");

        var sled = await StatusAsync(redaktor, token, lichna.Id, "Private");

        Assert.Equal("Private", sled.Status);

        var broyachi = await (await redaktor.IzpratiAsync(HttpMethod.Get, "/api/blog/posts/counts", token))
            .OkAsync<BroyachiNaBlogaTyalo>();

        Assert.True(broyachi.Private >= 1);
        Assert.Equal(
            broyachi.Published + broyachi.Drafts + broyachi.PendingReview + broyachi.Scheduled + broyachi.Private,
            broyachi.All);

        // Табът „Лични“ и „Всички“ я имат; „Чернови“ — не.
        var lichni = await (await redaktor.IzpratiAsync(HttpMethod.Get, $"/api/blog/posts?status=Private&search={duma}", token))
            .OkAsync<PublikaciiStranitsa>();
        var vsichki = await (await redaktor.IzpratiAsync(HttpMethod.Get, $"/api/blog/posts?search={duma}", token))
            .OkAsync<PublikaciiStranitsa>();
        var chernovi = await (await redaktor.IzpratiAsync(HttpMethod.Get, $"/api/blog/posts?status=Draft&search={duma}", token))
            .OkAsync<PublikaciiStranitsa>();

        Assert.Equal(lichna.Id, Assert.Single(lichni.Items).Id);
        Assert.Equal("Private", Assert.Single(vsichki.Items).Status);
        Assert.Empty(chernovi.Items);
    }

    [Fact]
    public async Task Ot_vseki_status_osven_koshcheto_i_chisti_nasrochvaneto()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);

        foreach (var otkade in new[] { "Draft", "PendingReview", "Published", "Scheduled" })
        {
            var publikaciya = await SazdayAsync(redaktor, token, $"От {otkade} " + Duma(), publikuvay: otkade == "Published");

            if (otkade is "PendingReview" or "Scheduled")
            {
                await StatusAsync(redaktor, token, publikaciya.Id, otkade, otkade == "Scheduled" ? DateTimeOffset.UtcNow.AddDays(3) : null);
            }

            var lichna = await StatusAsync(redaktor, token, publikaciya.Id, "Private");

            Assert.Equal("Private", lichna.Status);
            Assert.Null(lichna.ScheduledFor);
            Assert.Equal(publikaciya.PublishedAt, lichna.PublishedAt);
        }

        var vKoshcheto = await SazdayAsync(redaktor, token, "Кошче " + Duma());

        using var _ = await redaktor.IzpratiAsync(HttpMethod.Post, "/api/blog/posts/trash", token, new { ids = new[] { vKoshcheto.Id } });
        using var otkaz = await redaktor.IzpratiAsync(
            HttpMethod.Post, $"/api/blog/posts/{vKoshcheto.Id}/status", token, new { status = "Private" });

        Assert.Equal(HttpStatusCode.Conflict, otkaz.StatusCode);
        Assert.Contains("blog_post.trashed", await otkaz.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Vrashtane_v_publichna_pazi_parvata_data_a_nasrochvaneto_mozhe()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var publikuvana = await SazdayAsync(redaktor, token, "Обратно " + Duma(), publikuvay: true);

        await StatusAsync(redaktor, token, publikuvana.Id, "Private");
        var otnovo = await StatusAsync(redaktor, token, publikuvana.Id, "Published");

        Assert.Equal("Published", otnovo.Status);
        Assert.Equal(publikuvana.PublishedAt, otnovo.PublishedAt);

        // Към „Насрочена“ се минава както от чернова.
        var druga = await SazdayAsync(redaktor, token, "Насрочи " + Duma());

        await StatusAsync(redaktor, token, druga.Id, "Private");
        var kogato = DateTimeOffset.UtcNow.AddDays(2);
        var nasrochena = await StatusAsync(redaktor, token, druga.Id, "Scheduled", kogato);

        Assert.Equal("Scheduled", nasrochena.Status);
        Assert.NotNull(nasrochena.ScheduledFor);
    }

    [Fact]
    public async Task Nepoznat_status_kazva_i_lichna()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var publikaciya = await SazdayAsync(redaktor, token, "Непознат " + Duma());

        using var otgovor = await redaktor.IzpratiAsync(
            HttpMethod.Post, $"/api/blog/posts/{publikaciya.Id}/status", token, new { status = "Trashed" });
        var tekst = await otgovor.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, otgovor.StatusCode);
        Assert.Contains("blog_post.status_invalid", tekst);
        Assert.Contains("Лична", tekst);
    }

    // --- Магазинът ----------------------------------------------------------------

    [Fact]
    public async Task Nikade_v_magazina_dori_za_vlyazal_administrator()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var (_, tokenNaAdmina) = await AdminAsync(_fabrika);
        var duma = Duma();
        var kategoriya = await KategoriyaAsync(redaktor, token, "Лични " + duma);

        var vidima = await SazdayAsync(redaktor, token, $"Видима {duma}", publikuvay: true, kategorii: [kategoriya.Id]);

        // Никога публикувана и публикувана, после лична.
        var nikoga = await SazdayAsync(redaktor, token, $"Никога {duma}", kategorii: [kategoriya.Id]);
        var byvsha = await SazdayAsync(redaktor, token, $"Бивша {duma}", publikuvay: true, kategorii: [kategoriya.Id]);

        await StatusAsync(redaktor, token, nikoga.Id, "Private");
        await StatusAsync(redaktor, token, byvsha.Id, "Private");

        foreach (var tok in new[] { null, tokenNaAdmina })
        {
            // Списъкът — само видимата.
            var spisak = await (await VzemiAsync($"/api/blog/articles?search={duma}", tok)).OkAsync<StatiiStranitsa>();

            Assert.Equal([vidima.Slug], spisak.Items.Select(karta => karta.Url.Split('/')[^1]));

            // Лентата: нито в „Най-нови“, нито в броя на категорията.
            var lenta = await (await VzemiAsync("/api/blog/sidebar", tok)).OkAsync<LentaTyalo>();

            Assert.DoesNotContain(lenta.Latest, nova => nova.Title.Contains(duma, StringComparison.Ordinal) && nova.Title != vidima.Title);
            Assert.Equal(1, Assert.Single(lenta.Categories, red => red.Slug == kategoriya.Slug).PostsCount);

            // „Свързани статии“ на видимата — без личните.
            var statiya = await (await VzemiAsync("/api/blog/articles/" + vidima.Slug, tok)).OkAsync<StatiyaTyalo>();

            Assert.Empty(statiya.Related);

            // Сървърният списък `/blog`.
            using var blog = await VzemiAsync($"/blog?search={duma}", tok);
            var blogHtml = await blog.Content.ReadAsStringAsync();

            Assert.Contains($"Видима {duma}", blogHtml);
            Assert.DoesNotContain($"Никога {duma}", blogHtml);
            Assert.DoesNotContain($"Бивша {duma}", blogHtml);

            // Адресът: 404 за никога публикуваната, 410 за бившата — в API-то и на сървъра.
            using var nikogaApi = await VzemiAsync("/api/blog/articles/" + nikoga.Slug, tok);
            using var nikogaStranica = await VzemiAsync(PublicPaths.BlogPost(nikoga.Slug), tok);
            using var byvshaApi = await VzemiAsync("/api/blog/articles/" + byvsha.Slug, tok);
            using var byvshaStranica = await VzemiAsync(PublicPaths.BlogPost(byvsha.Slug), tok);

            Assert.Equal(HttpStatusCode.NotFound, nikogaApi.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, nikogaStranica.StatusCode);
            Assert.Equal(HttpStatusCode.Gone, byvshaApi.StatusCode);
            Assert.Equal(HttpStatusCode.Gone, byvshaStranica.StatusCode);
            Assert.DoesNotContain("Текст на статията.", await byvshaStranica.Content.ReadAsStringAsync());

            // Коментарите ѝ също ги няма.
            using var komentari = await VzemiAsync($"/api/blog/articles/{byvsha.Slug}/comments", tok);

            Assert.Equal(HttpStatusCode.Gone, komentari.StatusCode);
        }
    }

    [Fact]
    public async Task Komentar_kam_lichna_e_otkazan()
    {
        var (redaktor, token) = await RedaktorAsync(_fabrika);
        var (klient, tokenNaKlienta, _) = await KlientAsync(_fabrika);
        var lichna = await SazdayAsync(redaktor, token, "Коментар към лична " + Duma(), publikuvay: true);

        await StatusAsync(redaktor, token, lichna.Id, "Private");

        using var zayavka = TestoviPomoshtnitsi.Zayavka(
            HttpMethod.Post, $"/api/blog/articles/{lichna.Slug}/comments", accessToken: tokenNaKlienta);

        zayavka.Headers.Add(Pero.Domain.Common.RateLimits.TestIpHeader, $"10.9.{Random.Shared.Next(1, 250)}.{Random.Shared.Next(1, 250)}");
        zayavka.Content = System.Net.Http.Json.JsonContent.Create(new { body = "Здравейте", parentId = (Guid?)null, name = (string?)null });

        using var otgovor = await klient.SendAsync(zayavka);

        Assert.False(otgovor.IsSuccessStatusCode);
        Assert.Contains("blog_comment.closed", await otgovor.Content.ReadAsStringAsync());

        var vBazata = await _fabrika.VBazataAsync(baza =>
            Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(
                baza.BlogComments, red => red.BlogPostId == lichna.Id));

        Assert.Equal(0, vBazata);
    }
}
