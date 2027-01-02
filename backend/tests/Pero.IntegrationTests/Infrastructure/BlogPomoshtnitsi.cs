using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pero.Domain.Blog;
using Pero.Domain.Common;

namespace Pero.IntegrationTests.Infrastructure;

public sealed record BlogSnimkaTyalo(Guid Id, string? Alt);

public sealed record PublikaciyaTyalo(
    Guid Id,
    string Title,
    string Slug,
    string ContentHtml,
    string Status,
    Guid AuthorId,
    string AuthorName,
    BlogSnimkaTyalo? FeaturedImage,
    Guid[] CategoryIds,
    Guid[] TagIds,
    bool CommentsEnabled,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? ScheduledFor,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset ServerNow);

public sealed record PublikaciyaRedTyalo(
    Guid Id,
    string Title,
    string Slug,
    string Status,
    string AuthorName,
    string[] Categories,
    string[] Tags,
    int ApprovedComments,
    int PendingComments,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? ScheduledFor,
    DateTimeOffset UpdatedAt);

public sealed record PublikaciiStranitsa(PublikaciyaRedTyalo[] Items, int Page, int PageSize, int Total);

public sealed record BroyachiNaBlogaTyalo(int All, int Published, int Drafts, int PendingReview, int Scheduled, int Trashed, int Private);

public sealed record OtchetTyalo(int Succeeded, PropusnatTyalo[] Skipped);

public sealed record PropusnatTyalo(Guid Id, string Name, string Reason);

public sealed record BlogKategoriyaTyalo(
    Guid Id, Guid? ParentId, string Name, string Slug, string? Description, int Depth, int PostsCount);

public sealed record BlogEtiketTyalo(Guid Id, string Name, string Slug, string? Description, int PostsCount);

public sealed record BlogEtiketiStranitsa(BlogEtiketTyalo[] Items, int Page, int PageSize, int Total);

public sealed record AvtorTyalo(Guid Id, string Name);

public sealed record ProduktovaKartichkaTyalo(Guid Id, string Name, Guid? ImageMediaAssetId, decimal? Price, bool Visible);

/// <summary>Общото на тестовете на блога: входовете по роли и създаването на записи.</summary>
public static class BlogPomoshtnitsi
{
    /// <summary>Уникална дума: базата е обща, а адресите са уникални в целия блог.</summary>
    public static string Duma() => Guid.NewGuid().ToString("N")[..12];

    public static async Task<(HttpClient Klient, string Token)> VlezAsync(PeroApiFactory fabrika, string imeyl)
    {
        var klient = await fabrika.KlientAsync();
        var sesiya = await klient.VlezAsync(imeyl);

        return (klient, sesiya.AccessToken);
    }

    public static Task<(HttpClient Klient, string Token)> RedaktorAsync(PeroApiFactory fabrika) =>
        VlezAsync(fabrika, PeroApiFactory.RedaktorImeyl);

    public static Task<(HttpClient Klient, string Token)> AdminAsync(PeroApiFactory fabrika) =>
        VlezAsync(fabrika, PeroApiFactory.AdminImeyl);

    public static Task<(HttpClient Klient, string Token)> UpravitelAsync(PeroApiFactory fabrika) =>
        VlezAsync(fabrika, PeroApiFactory.UpravitelImeyl);

    /// <summary>Клиент с профил: готов няма, затова е временен (2.3).</summary>
    public static async Task<(HttpClient Klient, string Token, string Imeyl)> KlientAsync(PeroApiFactory fabrika)
    {
        var imeyl = await fabrika.SazdayVremenenAsync(Roles.Customer);
        var (klient, token) = await VlezAsync(fabrika, imeyl);

        return (klient, token, imeyl);
    }

    public static async Task<HttpResponseMessage> IzpratiAsync(
        this HttpClient klient,
        HttpMethod metod,
        string pat,
        string? token,
        object? tyalo = null)
    {
        using var zayavka = TestoviPomoshtnitsi.Zayavka(metod, pat, accessToken: token);

        if (tyalo is not null)
        {
            zayavka.Content = JsonContent.Create(tyalo);
        }

        return await klient.SendAsync(zayavka);
    }

    public static async Task<T> OkAsync<T>(this HttpResponseMessage otgovor, HttpStatusCode ochakvan = HttpStatusCode.OK)
    {
        if (otgovor.StatusCode != ochakvan)
        {
            throw new InvalidOperationException(
                $"Очакван {ochakvan}, дойде {otgovor.StatusCode}: {await otgovor.Content.ReadAsStringAsync()}");
        }

        return (await otgovor.Content.ReadFromJsonAsync<T>())!;
    }

    public static async Task<PublikaciyaTyalo> SazdayAsync(
        HttpClient klient,
        string token,
        string zaglavie,
        string? slug = null,
        string? tekst = null,
        bool publikuvay = false,
        Guid[]? kategorii = null,
        Guid[]? etiketi = null,
        Guid? snimka = null,
        Guid? avtor = null,
        bool komentari = true)
    {
        using var otgovor = await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/posts", token, new
        {
            title = zaglavie,
            slug,
            contentHtml = tekst ?? "<p>Текст на статията.</p>",
            categoryIds = kategorii ?? [],
            tagIds = etiketi ?? [],
            featuredImageMediaAssetId = snimka,
            authorId = avtor,
            commentsEnabled = komentari,
            publish = publikuvay,
        });

        return await otgovor.OkAsync<PublikaciyaTyalo>(HttpStatusCode.Created);
    }

    public static async Task<PublikaciyaTyalo> PromeniAsync(
        HttpClient klient,
        string token,
        PublikaciyaTyalo publikaciya,
        string? zaglavie = null,
        string? slug = null,
        string? tekst = null,
        Guid[]? kategorii = null,
        Guid[]? etiketi = null,
        bool? komentari = null)
    {
        using var otgovor = await klient.IzpratiAsync(HttpMethod.Put, $"/api/blog/posts/{publikaciya.Id}", token, new
        {
            title = zaglavie ?? publikaciya.Title,
            slug = slug ?? publikaciya.Slug,
            contentHtml = tekst ?? publikaciya.ContentHtml,
            categoryIds = kategorii ?? publikaciya.CategoryIds,
            tagIds = etiketi ?? publikaciya.TagIds,
            featuredImageMediaAssetId = publikaciya.FeaturedImage?.Id,
            authorId = publikaciya.AuthorId,
            commentsEnabled = komentari ?? publikaciya.CommentsEnabled,
        });

        return await otgovor.OkAsync<PublikaciyaTyalo>();
    }

    public static async Task<PublikaciyaTyalo> StatusAsync(
        HttpClient klient,
        string token,
        Guid id,
        string status,
        DateTimeOffset? kogato = null)
    {
        using var otgovor = await klient.IzpratiAsync(
            HttpMethod.Post, $"/api/blog/posts/{id}/status", token, new { status, scheduledFor = kogato });

        return await otgovor.OkAsync<PublikaciyaTyalo>();
    }

    public static async Task<BlogKategoriyaTyalo> KategoriyaAsync(
        HttpClient klient,
        string token,
        string ime,
        Guid? roditel = null,
        string? slug = null)
    {
        using var otgovor = await klient.IzpratiAsync(
            HttpMethod.Post, "/api/blog/categories", token, new { name = ime, slug, parentId = roditel });

        return await otgovor.OkAsync<BlogKategoriyaTyalo>(HttpStatusCode.Created);
    }

    public static async Task<BlogEtiketTyalo> EtiketAsync(HttpClient klient, string token, string ime, string? slug = null)
    {
        using var otgovor = await klient.IzpratiAsync(HttpMethod.Post, "/api/blog/tags", token, new { name = ime, slug });

        return await otgovor.OkAsync<BlogEtiketTyalo>(HttpStatusCode.Created);
    }

    /// <summary>Коментар направо в базата: за броячите в панела, преди Етап 6.</summary>
    public static Task KomentarVBazataAsync(
        this PeroApiFactory fabrika,
        Guid publikaciya,
        BlogCommentStatus status,
        Guid? roditel = null,
        string tekst = "Коментар.",
        string ime = "Мария П.",
        Guid? potrebitel = null,
        DateTimeOffset? kogato = null) =>
        fabrika.VBazataAsync(async baza =>
        {
            baza.BlogComments.Add(new BlogComment
            {
                Id = Guid.CreateVersion7(),
                BlogPostId = publikaciya,
                ParentId = roditel,
                UserId = potrebitel,
                AuthorName = ime,
                Body = tekst,
                Status = status,
                ApprovedAt = status == BlogCommentStatus.Approved ? DateTimeOffset.UtcNow : null,
            });

            await baza.SaveChangesAsync();

            if (kogato is { } moment)
            {
                await baza.BlogComments
                    .Where(red => red.BlogPostId == publikaciya && red.Body == tekst)
                    .ExecuteUpdateAsync(red => red.SetProperty(pole => pole.CreatedAt, moment));
            }

            return 0;
        });

    /// <summary>Продукт с марка и категория; публикуваният има снимка в базата.</summary>
    public static async Task<(Guid Id, string Slug)> ProduktAsync(
        this PeroApiFactory fabrika,
        string ime,
        decimal cena,
        bool publikuvay)
    {
        var admin = await fabrika.KatoAsync(PeroApiFactory.AdminImeyl);
        var prefiks = "blog-" + Duma();
        var osnova = await admin.OsnovaAsync(prefiks);
        var produkt = await admin.SazdayAsync<ProduktDetailTyalo>(
            "/api/products",
            // Без „Писалка“ в краткото описание: то влиза в търсенето на каталога и
            // в общата база избутва чужда сцена от първата страница (виж `TyaloNaProdukt`).
            ProduktPomoshtnitsi.TyaloNaProdukt(
                osnova, ime, prefiks + "-produkt", sku: prefiks.ToUpperInvariant(), cena: cena,
                kratko: "Продукт от сцената на блога."));

        if (publikuvay)
        {
            await fabrika.PublikuvayAsync(admin, produkt.Id);
        }

        return (produkt.Id, produkt.Slug);
    }

    public static Task<Guid> IdNaPotrebitelAsync(this PeroApiFactory fabrika, string imeyl) =>
        fabrika.VBazataAsync(baza => baza.Users.Where(red => red.Email == imeyl).Select(red => red.Id).SingleAsync());
}
