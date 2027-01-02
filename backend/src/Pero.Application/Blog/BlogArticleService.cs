using Microsoft.EntityFrameworkCore;
using Pero.Application.Catalog;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Seo;
using Pero.Domain.Blog;
using Pero.Domain.Catalog;
using Pero.Domain.Seo;

namespace Pero.Application.Blog;

/// <summary>
/// Блогът в магазина (5.1). Броят заявки е постоянен: категориите се четат
/// веднъж (десетки са) и първата по дървото се избира в паметта; авторът,
/// картинката и броят коментари са в проекцията на страницата.
/// </summary>
public class BlogArticleService : IBlogArticleService
{
    public const string NyamaYa = "Няма такава статия.";

    private readonly IPeroDbContext _context;
    private readonly ISeoSettingsService _nastroyki;
    private readonly CatalogCards _karti;

    public BlogArticleService(IPeroDbContext context, ISeoSettingsService nastroyki, CatalogCards karti)
    {
        _context = context;
        _nastroyki = nastroyki;
        _karti = karti;
    }

    public async Task<Result<PagedResult<BlogArticleCard>>> ListAsync(
        BlogArticleQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!BlogLimits.ListPageSizes.Contains(query.PageSize))
        {
            return Result<PagedResult<BlogArticleCard>>.Failure(
                "blog.page_size_invalid",
                $"Статиите на страница са {string.Join(", ", BlogLimits.ListPageSizes)}.");
        }

        var stranica = Math.Max(1, query.Page);
        var kategorii = await KategoriiteAsync(cancellationToken);
        var zapitvane = _context.BlogPosts.AsNoTracking().Where(statiya => statiya.Status == BlogPostStatus.Published);

        var tarsene = Tavan(query.Search);

        // По заглавието и по имената на категориите и етикетите (5.1).
        if (!string.IsNullOrEmpty(tarsene))
        {
            zapitvane = zapitvane.Where(statiya =>
                statiya.Title.Contains(tarsene)
                || statiya.Categories.Any(vrazka => vrazka.BlogCategory!.Name.Contains(tarsene))
                || statiya.Tags.Any(vrazka => vrazka.BlogTag!.Name.Contains(tarsene)));
        }

        var kategoriya = Tavan(query.Kategoriya);

        if (!string.IsNullOrEmpty(kategoriya))
        {
            // Непозната категория е празен списък, не грешка: старата връзка
            // към изтрита категория не е вина на посетителя.
            var izbrana = kategorii.Vsichki.FirstOrDefault(red => red.Slug == kategoriya);
            var idta = izbrana is null
                ? []
                : BlogCategoryTree.SNaslednicite(kategorii.Vazli, izbrana.Id).ToList();

            zapitvane = zapitvane.Where(statiya => statiya.Categories.Any(vrazka => idta.Contains(vrazka.BlogCategoryId)));
        }

        var etiket = Tavan(query.Etiket);

        if (!string.IsNullOrEmpty(etiket))
        {
            zapitvane = zapitvane.Where(statiya => statiya.Tags.Any(vrazka => vrazka.BlogTag!.Slug == etiket));
        }

        var obshto = await zapitvane.CountAsync(cancellationToken);
        var magazin = (await _nastroyki.GetAsync(cancellationToken)).Site.Name;

        var karti = await KartiAsync(
            zapitvane
                .OrderByDescending(statiya => statiya.PublishedAt)
                .ThenByDescending(statiya => statiya.Id)
                .Skip((stranica - 1) * query.PageSize)
                .Take(query.PageSize),
            kategorii,
            magazin,
            cancellationToken);

        return Result<PagedResult<BlogArticleCard>>.Success(
            new PagedResult<BlogArticleCard>(karti, stranica, query.PageSize, obshto));
    }

    public async Task<BlogSidebar> SidebarAsync(CancellationToken cancellationToken = default)
    {
        var kategorii = await KategoriiteAsync(cancellationToken);

        var vrazki = await _context.BlogPostCategories
            .AsNoTracking()
            .Where(vrazka => vrazka.BlogPost!.Status == BlogPostStatus.Published)
            .Select(vrazka => new { vrazka.BlogPostId, vrazka.BlogCategoryId })
            .ToListAsync(cancellationToken);

        var broy = BlogCategoryTree.BroyVDarvoto(
            kategorii.Vazli,
            vrazki.Select(vrazka => (vrazka.BlogPostId, vrazka.BlogCategoryId)));

        // Само категории с публикувани статии в тях или под тях (5.1).
        var redove = kategorii.Podredeni
            .Where(red => broy.ContainsKey(red.Node.Id))
            .Select(red => new BlogSidebarCategory(
                red.Node.Name,
                kategorii.PoId[red.Node.Id].Slug,
                red.Depth,
                broy[red.Node.Id]))
            .ToList();

        var nay = await _context.BlogPosts
            .AsNoTracking()
            .Where(statiya => statiya.Status == BlogPostStatus.Published)
            .OrderByDescending(statiya => statiya.PublishedAt)
            .ThenByDescending(statiya => statiya.Id)
            .Take(BlogLimits.LatestCount)
            .Select(statiya => new { statiya.Title, statiya.Slug, statiya.PublishedAt })
            .ToListAsync(cancellationToken);

        return new BlogSidebar(
            redove,
            nay.Select(red => new BlogLatestArticle(red.Title, PublicPaths.BlogPost(red.Slug), red.PublishedAt!.Value)).ToList());
    }

    public async Task<Result<BlogArticlePage>> PageAsync(string slug, CancellationToken cancellationToken = default)
    {
        var statiya = await _context.BlogPosts
            .AsNoTracking()
            .Where(red => red.Slug == slug)
            .Select(red => new
            {
                red.Id,
                red.Title,
                red.Slug,
                red.ContentHtml,
                red.Status,
                red.PublishedAt,
                red.CreatedAt,
                red.UpdatedAt,
                red.Template,
                red.FeaturedImageMediaAssetId,
                Alt = _context.MediaAssets
                    .Where(fayl => fayl.Id == red.FeaturedImageMediaAssetId)
                    .Select(fayl => fayl.AltText)
                    .FirstOrDefault(),
                Nadpis = _context.MediaAssets
                    .Where(fayl => fayl.Id == red.FeaturedImageMediaAssetId)
                    .Select(fayl => fayl.ShortDescription)
                    .FirstOrDefault(),
                Ime = red.Author!.FirstName,
                Familiya = red.Author!.LastName,
                red.CommentsEnabled,
                Kategorii = red.Categories.Select(vrazka => vrazka.BlogCategoryId).ToList(),
                Etiketi = red.Tags
                    .Select(vrazka => new { vrazka.BlogTag!.Name, vrazka.BlogTag.Slug })
                    .ToList(),
                Komentari = red.Comments.AsQueryable().Count(BlogCommentRules.VidimIzraz),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (statiya is null)
        {
            return Result<BlogArticlePage>.Failure("blog.article_not_found", NyamaYa);
        }

        // Като `ProductPageService.PageAsync`: 410 за свалената — адресът ѝ е
        // бил навън; 404 за всичко, което отвън никой не е виждал.
        if (BlogPostStatusRules.IsWithdrawn(statiya.Status, statiya.PublishedAt))
        {
            return Result<BlogArticlePage>.Failure("blog.article_withdrawn", "Статията е свалена от блога.");
        }

        if (!BlogPostStatusRules.VMagazina(statiya.Status))
        {
            return Result<BlogArticlePage>.Failure("blog.article_not_found", NyamaYa);
        }

        var kategorii = await KategoriiteAsync(cancellationToken);
        var magazin = (await _nastroyki.GetAsync(cancellationToken)).Site.Name;
        var sadarzhanie = BlogContent.ZaMagazina(statiya.ContentHtml, await KartichkiteAsync(statiya.ContentHtml, cancellationToken));

        var svoi = kategorii.Podredeni
            .Where(red => statiya.Kategorii.Contains(red.Node.Id))
            .Select(red => new BlogTermLink(red.Node.Name, kategorii.PoId[red.Node.Id].Slug))
            .ToList();

        // „Свързани статии“: най-новите публикувани от категориите ѝ, без нея.
        var svarzani = statiya.Kategorii.Count == 0
            ? []
            : await KartiAsync(
                _context.BlogPosts
                    .AsNoTracking()
                    .Where(red => red.Status == BlogPostStatus.Published
                        && red.Id != statiya.Id
                        && red.Categories.Any(vrazka => statiya.Kategorii.Contains(vrazka.BlogCategoryId)))
                    .OrderByDescending(red => red.PublishedAt)
                    .ThenByDescending(red => red.Id)
                    .Take(BlogLimits.RelatedCount),
                kategorii,
                magazin,
                cancellationToken);

        return Result<BlogArticlePage>.Success(new BlogArticlePage(
            statiya.Title,
            PublicPaths.BlogPost(statiya.Slug),
            sadarzhanie.Html,
            sadarzhanie.Contents.Select(zaglavie => new BlogContentsItem(zaglavie.Id, zaglavie.Text, zaglavie.Level)).ToList(),
            BlogReading.Minuti(statiya.ContentHtml),
            statiya.FeaturedImageMediaAssetId is { } snimka
                ? new BlogArticleImage(snimka, statiya.Alt, string.IsNullOrWhiteSpace(statiya.Nadpis) ? null : statiya.Nadpis.Trim())
                : null,
            BlogAuthor.ImeVMagazina(statiya.Ime, statiya.Familiya, magazin),
            statiya.PublishedAt,
            statiya.PublishedAt is { } publikuvana ? BlogArticleDates.Obnovena(publikuvana, statiya.UpdatedAt) : null,
            statiya.Status == BlogPostStatus.Published,
            svoi,
            statiya.Etiketi
                .OrderBy(etiket => etiket.Name, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("bg-BG"), true))
                .Select(etiket => new BlogTermLink(etiket.Name, etiket.Slug))
                .ToList(),
            statiya.CommentsEnabled,
            statiya.Komentari,
            svarzani,
            statiya.Template.ToString()));
    }

    // --- Помощници --------------------------------------------------------

    /// <summary>
    /// Думата от адреса, до 200 знака. Без отказ: по-дългото е непозната дума и
    /// дава празен списък, а сървърната страница излиза цяла (не 400).
    /// </summary>
    private static string? Tavan(string? duma)
    {
        var izchistena = duma?.Trim();

        return izchistena is { Length: > BlogLimits.TitleMax } ? izchistena[..BlogLimits.TitleMax] : izchistena;
    }

    private sealed record Kategoriya(Guid Id, Guid? ParentId, string Name, string Slug);

    private sealed record Kategorii(
        IReadOnlyList<Kategoriya> Vsichki,
        IReadOnlyList<BlogTermNode> Vazli,
        IReadOnlyList<BlogTermRow> Podredeni,
        IReadOnlyDictionary<Guid, Kategoriya> PoId);

    /// <summary>Всички категории с една заявка: редът на дървото е в паметта.</summary>
    private async Task<Kategorii> KategoriiteAsync(CancellationToken cancellationToken)
    {
        var vsichki = await _context.BlogCategories
            .AsNoTracking()
            .Select(red => new Kategoriya(red.Id, red.ParentId, red.Name, red.Slug))
            .ToListAsync(cancellationToken);

        var vazli = vsichki.Select(red => new BlogTermNode(red.Id, red.ParentId, red.Name)).ToList();

        return new Kategorii(vsichki, vazli, BlogCategoryTree.Podredi(vazli), vsichki.ToDictionary(red => red.Id));
    }

    /// <summary>Картите на една страница с една заявка; откъсът и минутите — в паметта.</summary>
    private async Task<IReadOnlyList<BlogArticleCard>> KartiAsync(
        IQueryable<Pero.Domain.Blog.BlogPost> zapitvane,
        Kategorii kategorii,
        string magazin,
        CancellationToken cancellationToken)
    {
        var redove = await zapitvane
            .Select(red => new
            {
                red.Title,
                red.Slug,
                red.ContentHtml,
                red.PublishedAt,
                red.FeaturedImageMediaAssetId,
                Alt = _context.MediaAssets
                    .Where(fayl => fayl.Id == red.FeaturedImageMediaAssetId)
                    .Select(fayl => fayl.AltText)
                    .FirstOrDefault(),
                Ime = red.Author!.FirstName,
                Familiya = red.Author!.LastName,
                Kategorii = red.Categories.Select(vrazka => vrazka.BlogCategoryId).ToList(),

                // Видимите (`BlogCommentRules.VidimIzraz`): едно число навсякъде в магазина (5.1).
                Komentari = red.Comments.AsQueryable().Count(BlogCommentRules.VidimIzraz),
            })
            .ToListAsync(cancellationToken);

        return redove
            .Select(red =>
            {
                var parva = BlogCategoryTree.Parva(kategorii.Podredeni, red.Kategorii);

                return new BlogArticleCard(
                    red.Title,
                    PublicPaths.BlogPost(red.Slug),
                    BlogExcerpt.Ot(red.ContentHtml),
                    BlogReading.Minuti(red.ContentHtml),
                    red.FeaturedImageMediaAssetId is { } snimka ? new BlogImage(snimka, red.Alt) : null,
                    BlogAuthor.ImeVMagazina(red.Ime, red.Familiya, magazin),
                    red.PublishedAt!.Value,
                    parva is { } id ? new BlogTermLink(kategorii.PoId[id].Name, kategorii.PoId[id].Slug) : null,
                    red.Komentari);
            })
            .ToList();
    }

    /// <summary>
    /// Картичките на продуктите в статията (решение 7): цената е текущата,
    /// непубликуваният (и изтритият) няма картичка и блокът му изчезва.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, BlogProductCard>> KartichkiteAsync(
        string html,
        CancellationToken cancellationToken)
    {
        var idta = BlogContent.Produkti(html);

        if (idta.Count == 0)
        {
            return new Dictionary<Guid, BlogProductCard>();
        }

        var publikuvani = await _context.Products
            .AsNoTracking()
            .Where(produkt => idta.Contains(produkt.Id) && produkt.Status == ProductStatus.Published)
            .Select(produkt => produkt.Id)
            .ToListAsync(cancellationToken);

        if (publikuvani.Count == 0)
        {
            return new Dictionary<Guid, BlogProductCard>();
        }

        var karti = await _karti.KartiAsync(publikuvani, null, cancellationToken);

        return karti.ToDictionary(
            karta => karta.Id,
            karta => new BlogProductCard(
                karta.Id,
                karta.Name,
                karta.Url,
                karta.ImageMediaAssetId,
                karta.ImageAlt,
                karta.MinPrice,
                karta.MinPriceBgn,
                karta.IsPriceRange,
                karta.InStock));
    }
}
