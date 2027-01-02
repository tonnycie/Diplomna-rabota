using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Catalog;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Seo;
using Pero.Domain.Audit;
using Pero.Domain.Blog;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Identity;
using Pero.Domain.Media;
using Pero.Domain.Seo;

namespace Pero.Application.Blog;

/// <summary>
/// Публикациите в панела (2.1). Статусите, насрочването и кошчето повтарят
/// продукта (решение 4), без проверката за пълнота: статията няма какво да
/// липсва, за да се публикува.
/// </summary>
public class BlogPostService : IBlogPostService
{
    private const string NyamaYa = "Няма такава публикация.";
    private const string VKoshcheto = "Публикацията е в кошчето. Първо я възстанови.";

    private readonly IPeroDbContext _context;
    private readonly ICurrentUser _tekusht;
    private readonly IDateTime _chasovnik;
    private readonly IRedirectWriter _prenasochvaniya;
    private readonly CatalogCards _karti;
    private readonly IAuditLog _dnevnik;
    private readonly ILogger<BlogPostService> _logger;

    public BlogPostService(
        IPeroDbContext context,
        ICurrentUser tekusht,
        IDateTime chasovnik,
        IRedirectWriter prenasochvaniya,
        CatalogCards karti,
        IAuditLog dnevnik,
        ILogger<BlogPostService> logger)
    {
        _context = context;
        _tekusht = tekusht;
        _chasovnik = chasovnik;
        _prenasochvaniya = prenasochvaniya;
        _karti = karti;
        _dnevnik = dnevnik;
        _logger = logger;
    }

    public async Task<PagedResult<BlogPostRow>> SearchAsync(
        BlogPostQuery query,
        CancellationToken cancellationToken = default)
    {
        var zapitvane = _context.BlogPosts.AsNoTracking();

        // Кошчето излиза само когато е поискано: иначе „Всички“ би показвало и
        // изхвърленото.
        zapitvane = Enum.TryParse<BlogPostStatus>(query.Status, ignoreCase: false, out var status)
            && !string.IsNullOrEmpty(query.Status)
            ? zapitvane.Where(publikaciya => publikaciya.Status == status)
            : zapitvane.Where(publikaciya => publikaciya.Status != BlogPostStatus.Trashed);

        var tarsene = query.Search?.Trim();

        if (!string.IsNullOrEmpty(tarsene))
        {
            zapitvane = zapitvane.Where(publikaciya => publikaciya.Title.Contains(tarsene));
        }

        var obshto = await zapitvane.CountAsync(cancellationToken);

        // Една заявка за страницата: авторът, имената на термините и броят на
        // коментарите са в проекцията. Броят заявки не зависи от редовете.
        var redove = await zapitvane
            .OrderByDescending(publikaciya => publikaciya.PublishedAt ?? publikaciya.CreatedAt)
            .ThenByDescending(publikaciya => publikaciya.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(publikaciya => new
            {
                publikaciya.Id,
                publikaciya.Title,
                publikaciya.Slug,
                publikaciya.Status,
                Ime = publikaciya.Author!.FirstName,
                Familiya = publikaciya.Author!.LastName,
                Potrebitelsko = publikaciya.Author!.UserName,
                Kategorii = publikaciya.Categories
                    .Select(vrazka => vrazka.BlogCategory!.Name)
                    .OrderBy(ime => ime)
                    .ToList(),
                Etiketi = publikaciya.Tags
                    .Select(vrazka => vrazka.BlogTag!.Name)
                    .OrderBy(ime => ime)
                    .ToList(),
                Odobreni = publikaciya.Comments.Count(komentar => komentar.Status == BlogCommentStatus.Approved),
                Chakashti = publikaciya.Comments.Count(komentar => komentar.Status == BlogCommentStatus.Pending),
                Vsichki = publikaciya.Comments.Count(),
                publikaciya.PublishedAt,
                publikaciya.ScheduledFor,
                publikaciya.CreatedAt,
                publikaciya.UpdatedAt,
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<BlogPostRow>(
            redove.Select(red => new BlogPostRow(
                    red.Id,
                    red.Title,
                    red.Slug,
                    red.Status.ToString(),
                    BlogAuthor.ImeVPanela(red.Ime, red.Familiya, red.Potrebitelsko),
                    red.Kategorii,
                    red.Etiketi,
                    red.Odobreni,
                    red.Chakashti,
                    red.Vsichki,
                    red.PublishedAt,
                    red.ScheduledFor,
                    red.UpdatedAt ?? red.CreatedAt))
                .ToList(),
            query.Page,
            query.PageSize,
            obshto);
    }

    public async Task<BlogPostCounts> CountsAsync(CancellationToken cancellationToken = default)
    {
        // Една заявка: отделните броения виждат базата в различни мигове.
        var poStatus = await _context.BlogPosts
            .GroupBy(publikaciya => publikaciya.Status)
            .Select(grupa => new { Status = grupa.Key, Broy = grupa.Count() })
            .ToDictionaryAsync(red => red.Status, red => red.Broy, cancellationToken);

        var koshche = poStatus.GetValueOrDefault(BlogPostStatus.Trashed);

        return new BlogPostCounts(
            All: poStatus.Values.Sum() - koshche,
            Published: poStatus.GetValueOrDefault(BlogPostStatus.Published),
            Drafts: poStatus.GetValueOrDefault(BlogPostStatus.Draft),
            PendingReview: poStatus.GetValueOrDefault(BlogPostStatus.PendingReview),
            Scheduled: poStatus.GetValueOrDefault(BlogPostStatus.Scheduled),
            Trashed: koshche,
            Private: poStatus.GetValueOrDefault(BlogPostStatus.Private));
    }

    public async Task<Result<BlogPostDetail>> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var publikaciya = await _context.BlogPosts
            .AsNoTracking()
            .Where(red => red.Id == id)
            .Select(red => new
            {
                Zapis = red,
                Ime = red.Author!.FirstName,
                Familiya = red.Author!.LastName,
                Potrebitelsko = red.Author!.UserName,
                Kategorii = red.Categories.Select(vrazka => vrazka.BlogCategoryId).ToList(),
                Etiketi = red.Tags.Select(vrazka => vrazka.BlogTagId).ToList(),
                Alt = _context.MediaAssets
                    .Where(fayl => fayl.Id == red.FeaturedImageMediaAssetId)
                    .Select(fayl => fayl.AltText)
                    .FirstOrDefault(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (publikaciya is null)
        {
            return Result<BlogPostDetail>.Failure("blog_post.not_found", NyamaYa);
        }

        var zapis = publikaciya.Zapis;

        return Result<BlogPostDetail>.Success(new BlogPostDetail(
            zapis.Id,
            zapis.Title,
            zapis.Slug,
            zapis.ContentHtml,
            zapis.Status.ToString(),
            zapis.AuthorId,
            BlogAuthor.ImeVPanela(publikaciya.Ime, publikaciya.Familiya, publikaciya.Potrebitelsko),
            zapis.FeaturedImageMediaAssetId is { } snimka ? new BlogImageRef(snimka, publikaciya.Alt) : null,
            publikaciya.Kategorii,
            publikaciya.Etiketi,
            zapis.CommentsEnabled,
            zapis.PublishedAt,
            zapis.ScheduledFor,
            zapis.CreatedAt,
            zapis.UpdatedAt,
            _chasovnik.Now,
            zapis.Template.ToString()));
    }

    public async Task<Result<BlogPostDetail>> CreateAsync(
        BlogPostCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        // Авторът по подразбиране е човекът, който създава (решение 10).
        var avtor = request.AuthorId ?? _tekusht.UserId;

        if (avtor is not { } idNaAvtora
            || (request.AuthorId is not null && !await MozheDaEAvtorAsync(idNaAvtora, cancellationToken)))
        {
            return Result<BlogPostDetail>.Failure("blog_post.author_invalid", NevalidenAvtor);
        }

        var proverka = await ProveriVrazkiteAsync(
            request.CategoryIds, request.TagIds, request.FeaturedImageMediaAssetId, cancellationToken);

        if (proverka is { } otkaz)
        {
            return Result<BlogPostDetail>.Failure(otkaz.Kod, otkaz.Tekst);
        }

        var iskan = BlogSlug.Iskan(request.Slug, request.Title);
        var id = Guid.CreateVersion7();
        var sega = _chasovnik.Now;

        var publikaciya = new BlogPost
        {
            Id = id,
            Title = request.Title.Trim(),
            ContentHtml = HtmlSanitizer.CleanBlog(request.ContentHtml),
            AuthorId = idNaAvtora,
            FeaturedImageMediaAssetId = request.FeaturedImageMediaAssetId,
            CommentsEnabled = request.CommentsEnabled,

            // Липсващият е „Стандартен“; непознатият е спрян от валидатора.
            Template = BlogTemplates.Razberi(request.Template) ?? BlogTemplate.Standard,
            Status = request.Publish ? BlogPostStatus.Published : BlogPostStatus.Draft,
            PublishedAt = request.Publish ? sega : null,
        };

        _context.BlogPosts.Add(publikaciya);

        foreach (var kategoriya in (request.CategoryIds ?? []).Distinct())
        {
            _context.BlogPostCategories.Add(new BlogPostCategory { BlogPostId = id, BlogCategoryId = kategoriya });
        }

        foreach (var etiket in (request.TagIds ?? []).Distinct())
        {
            _context.BlogPostTags.Add(new BlogPostTag { BlogPostId = id, BlogTagId = etiket });
        }

        var zapis = await ZapishiSAdresAsync(publikaciya, iskan, null, cancellationToken);

        return zapis is { } greshka
            ? Result<BlogPostDetail>.Failure(greshka.Kod, greshka.Tekst)
            : await GetAsync(id, cancellationToken);
    }

    public async Task<Result<BlogPostDetail>> UpdateAsync(
        Guid id,
        BlogPostUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var publikaciya = await _context.BlogPosts.FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (publikaciya is null)
        {
            return Result<BlogPostDetail>.Failure("blog_post.not_found", NyamaYa);
        }

        if (publikaciya.Status == BlogPostStatus.Trashed)
        {
            return Result<BlogPostDetail>.Failure("blog_post.trashed", VKoshcheto);
        }

        // Непроменен автор, който вече няма право, не спира записа: човекът
        // пише текста, не сменя автора. Нов такъв е отказ.
        if (request.AuthorId is { } novAvtor
            && novAvtor != publikaciya.AuthorId
            && !await MozheDaEAvtorAsync(novAvtor, cancellationToken))
        {
            return Result<BlogPostDetail>.Failure("blog_post.author_invalid", NevalidenAvtor);
        }

        var proverka = await ProveriVrazkiteAsync(
            request.CategoryIds, request.TagIds, request.FeaturedImageMediaAssetId, cancellationToken);

        if (proverka is { } otkaz)
        {
            return Result<BlogPostDetail>.Failure(otkaz.Kod, otkaz.Tekst);
        }

        publikaciya.Title = request.Title.Trim();
        publikaciya.ContentHtml = HtmlSanitizer.CleanBlog(request.ContentHtml);
        publikaciya.AuthorId = request.AuthorId ?? publikaciya.AuthorId;
        publikaciya.FeaturedImageMediaAssetId = request.FeaturedImageMediaAssetId;
        publikaciya.CommentsEnabled = request.CommentsEnabled;

        // Липсващ шаблон не сменя записания (Етап 3).
        if (BlogTemplates.Razberi(request.Template) is { } shablon)
        {
            publikaciya.Template = shablon;
        }

        await ZameniVrazkiteAsync(id, request.CategoryIds ?? [], request.TagIds ?? [], cancellationToken);

        var zapis = await ZapishiSAdresAsync(
            publikaciya, BlogSlug.Iskan(request.Slug, request.Title), publikaciya.Slug, cancellationToken);

        return zapis is { } greshka
            ? Result<BlogPostDetail>.Failure(greshka.Kod, greshka.Tekst)
            : await GetAsync(id, cancellationToken);
    }

    public async Task<Result<BlogPostDetail>> SetStatusAsync(
        Guid id,
        BlogPostStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var publikaciya = await _context.BlogPosts.FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (publikaciya is null)
        {
            return Result<BlogPostDetail>.Failure("blog_post.not_found", NyamaYa);
        }

        if (publikaciya.Status == BlogPostStatus.Trashed)
        {
            return Result<BlogPostDetail>.Failure("blog_post.trashed", VKoshcheto);
        }

        if (!Enum.TryParse<BlogPostStatus>(request.Status, ignoreCase: false, out var cel)
            || cel is not (BlogPostStatus.Draft
                or BlogPostStatus.PendingReview
                or BlogPostStatus.Published
                or BlogPostStatus.Scheduled
                or BlogPostStatus.Private))
        {
            return Result<BlogPostDetail>.Failure(
                "blog_post.status_invalid",
                "Статусът е „Чернова“, „Очакваща преглед“, „Публична“, „Насрочена“ или „Лична“.");
        }

        // Същият избор втори път не променя нищо: няма нов ред в дневника.
        if (publikaciya.Status == cel
            && (cel != BlogPostStatus.Scheduled || publikaciya.ScheduledFor == request.ScheduledFor))
        {
            return await GetAsync(id, cancellationToken);
        }

        switch (cel)
        {
            case BlogPostStatus.Scheduled:
            {
                // Публикуваната вече е навън: „пусни я пак в 18:00“ не значи нищо.
                if (publikaciya.Status == BlogPostStatus.Published)
                {
                    return Result<BlogPostDetail>.Failure(
                        "blog_post.already_published", "Публикацията вече е публикувана.");
                }

                // Строго в бъдещето по часовника на сървъра (Р202).
                if (request.ScheduledFor is not { } chas || chas <= _chasovnik.Now)
                {
                    return Result<BlogPostDetail>.Failure(
                        "blog_post.schedule_in_past", "Не може да се избере такава дата.");
                }

                publikaciya.Status = BlogPostStatus.Scheduled;
                publikaciya.ScheduledFor = chas;

                break;
            }

            case BlogPostStatus.Published:
                // `PublishedAt` се слага при първото публикуване и не се мести.
                publikaciya.Status = BlogPostStatus.Published;
                publikaciya.PublishedAt ??= _chasovnik.Now;
                publikaciya.ScheduledFor = null;

                break;

            default:
                publikaciya.Status = cel;
                publikaciya.ScheduledFor = null;

                break;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public Task<BlogBulkResult> TrashAsync(BlogIdsRequest request, CancellationToken cancellationToken = default) =>
        MasovoAsync(request, publikaciya =>
        {
            if (publikaciya.Status == BlogPostStatus.Trashed)
            {
                return "Публикацията вече е в кошчето.";
            }

            // `PublishedAt` остава: по нея адресът е 410, а не 404. Насрочването
            // пада — иначе задачата би публикувала изхвърленото.
            publikaciya.Status = BlogPostStatus.Trashed;
            publikaciya.ScheduledFor = null;

            return null;
        }, cancellationToken);

    public Task<BlogBulkResult> RestoreAsync(BlogIdsRequest request, CancellationToken cancellationToken = default) =>
        MasovoAsync(request, publikaciya =>
        {
            if (publikaciya.Status != BlogPostStatus.Trashed)
            {
                return "Публикацията не е в кошчето.";
            }

            // Предишното състояние не се помни: върнатата е чернова (решение 4).
            publikaciya.Status = BlogPostStatus.Draft;
            publikaciya.ScheduledFor = null;

            return null;
        }, cancellationToken);

    public async Task<BlogBulkResult> DeleteAsync(BlogIdsRequest request, CancellationToken cancellationToken = default)
    {
        var iskani = request.Ids.Distinct().ToList();

        // Коментарите (и отговорите им) падат по каскадата в базата, а всяко
        // изтриване на коментар е изричен ред в дневника (6.1) — без текста и
        // без името. Една заявка за всички избрани.
        var komentari = await _context.BlogComments
            .AsNoTracking()
            .Where(komentar => iskani.Contains(komentar.BlogPostId))
            .Select(komentar => new { komentar.Id, komentar.BlogPostId, komentar.Status })
            .ToListAsync(cancellationToken);

        var poPublikaciya = komentari.ToLookup(komentar => komentar.BlogPostId);

        return await MasovoAsync(request, publikaciya =>
        {
            if (publikaciya.Status != BlogPostStatus.Trashed)
            {
                return "Изтрива се завинаги само от кошчето.";
            }

            foreach (var komentar in poPublikaciya[publikaciya.Id])
            {
                _dnevnik.Add(
                    AuditActions.BlogCommentDeleted,
                    BlogComment.AuditType,
                    komentar.Id.ToString(),
                    new { Publikaciya = publikaciya.Id, Predi = komentar.Status.ToString() });
            }

            _context.BlogPosts.Remove(publikaciya);

            return null;
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<BlogAuthorOption>> AuthorsAsync(CancellationToken cancellationToken = default)
    {
        var redove = await Avtori()
            .Select(potrebitel => new
            {
                potrebitel.Id,
                potrebitel.FirstName,
                potrebitel.LastName,
                potrebitel.UserName,
            })
            .ToListAsync(cancellationToken);

        return redove
            .Select(red => new BlogAuthorOption(red.Id, BlogAuthor.ImeVPanela(red.FirstName, red.LastName, red.UserName)))
            .OrderBy(red => red.Name, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("bg-BG"), true))
            .ToList();
    }

    public async Task<IReadOnlyList<BlogProductCardDto>> ProductCardsAsync(
        IReadOnlyList<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        var idta = ids.Distinct().Take(50).ToList();

        if (idta.Count == 0)
        {
            return [];
        }

        // Същата карта като в каталога: снимката и цената по едни правила.
        var karti = await _karti.KartiAsync(idta, null, cancellationToken);

        var publikuvani = await _context.Products
            .AsNoTracking()
            .Where(produkt => idta.Contains(produkt.Id) && produkt.Status == ProductStatus.Published)
            .Select(produkt => produkt.Id)
            .ToListAsync(cancellationToken);

        return karti
            .Select(karta => new BlogProductCardDto(
                karta.Id, karta.Name, karta.ImageMediaAssetId, karta.MinPrice, publikuvani.Contains(karta.Id)))
            .ToList();
    }

    public async Task<int> PublishDueScheduledAsync(CancellationToken cancellationToken = default)
    {
        // Ид-тата, не ентитите: всяка публикация минава в своя запис, за да не
        // спре една всичките.
        var uzreli = await _context.BlogPosts
            .AsNoTracking()
            .Where(red => red.Status == BlogPostStatus.Scheduled
                && red.ScheduledFor != null
                && red.ScheduledFor <= _chasovnik.Now)
            .Select(red => red.Id)
            .ToListAsync(cancellationToken);

        var publikuvani = 0;

        foreach (var id in uzreli)
        {
            var publikaciya = await _context.BlogPosts.FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

            // Междувременно върната в чернова или в кошчето: не е работа на задачата.
            if (publikaciya is not { Status: BlogPostStatus.Scheduled })
            {
                continue;
            }

            publikaciya.Status = BlogPostStatus.Published;
            publikaciya.PublishedAt ??= _chasovnik.Now;
            publikaciya.ScheduledFor = null;

            await _context.SaveChangesAsync(cancellationToken);
            publikuvani++;
        }

        return publikuvani;
    }

    // --- Помощници ----------------------------------------------------------

    private const string NevalidenAvtor =
        "Авторът трябва да е активен потребител с достъп до блога.";

    /// <summary>Активните потребители, чиято роля има `policy.content` в `RolePolicies`.</summary>
    private IQueryable<AppUser> Avtori() =>
        _context.Users
            .AsNoTracking()
            .Where(potrebitel => potrebitel.IsActive
                && _context.UserRoles.Any(rolya => rolya.UserId == potrebitel.Id
                    && _context.RolePolicies.Any(pravo =>
                        pravo.RoleId == rolya.RoleId && pravo.Policy == Policies.Content)));

    private Task<bool> MozheDaEAvtorAsync(Guid id, CancellationToken cancellationToken) =>
        Avtori().AnyAsync(potrebitel => potrebitel.Id == id, cancellationToken);

    private async Task<(string Kod, string Tekst)?> ProveriVrazkiteAsync(
        IReadOnlyList<Guid>? kategorii,
        IReadOnlyList<Guid>? etiketi,
        Guid? snimka,
        CancellationToken cancellationToken)
    {
        var iskaniKategorii = (kategorii ?? []).Distinct().ToList();

        if (iskaniKategorii.Count > 0
            && await _context.BlogCategories.CountAsync(red => iskaniKategorii.Contains(red.Id), cancellationToken)
                != iskaniKategorii.Count)
        {
            return ("blog_post.category_not_found", "Една от избраните категории я няма. Опресни страницата.");
        }

        var iskaniEtiketi = (etiketi ?? []).Distinct().ToList();

        if (iskaniEtiketi.Count > 0
            && await _context.BlogTags.CountAsync(red => iskaniEtiketi.Contains(red.Id), cancellationToken)
                != iskaniEtiketi.Count)
        {
            return ("blog_post.tag_not_found", "Един от избраните етикети го няма. Опресни страницата.");
        }

        // И видът, не само съществуването: в библиотеката има и PDF (Р183).
        if (snimka is { } id
            && !await _context.MediaAssets.AnyAsync(
                red => red.Id == id && red.Kind == MediaKind.Image, cancellationToken))
        {
            return ("media.not_found", "Избраната снимка я няма в библиотеката.");
        }

        return null;
    }

    /// <summary>
    /// Наборите се сменят по разлика: съставният ключ не бива да се трие и
    /// вкарва наново в едно записване.
    /// </summary>
    private async Task ZameniVrazkiteAsync(
        Guid id,
        IReadOnlyList<Guid> kategorii,
        IReadOnlyList<Guid> etiketi,
        CancellationToken cancellationToken)
    {
        var segaKategorii = await _context.BlogPostCategories
            .Where(vrazka => vrazka.BlogPostId == id)
            .ToListAsync(cancellationToken);

        _context.BlogPostCategories.RemoveRange(
            segaKategorii.Where(vrazka => !kategorii.Contains(vrazka.BlogCategoryId)));

        foreach (var nova in kategorii.Distinct().Where(kategoriya =>
            segaKategorii.TrueForAll(vrazka => vrazka.BlogCategoryId != kategoriya)))
        {
            _context.BlogPostCategories.Add(new BlogPostCategory { BlogPostId = id, BlogCategoryId = nova });
        }

        var segaEtiketi = await _context.BlogPostTags
            .Where(vrazka => vrazka.BlogPostId == id)
            .ToListAsync(cancellationToken);

        _context.BlogPostTags.RemoveRange(segaEtiketi.Where(vrazka => !etiketi.Contains(vrazka.BlogTagId)));

        foreach (var nov in etiketi.Distinct().Where(etiket =>
            segaEtiketi.TrueForAll(vrazka => vrazka.BlogTagId != etiket)))
        {
            _context.BlogPostTags.Add(new BlogPostTag { BlogPostId = id, BlogTagId = nov });
        }
    }

    /// <summary>
    /// Записът с краткото име (решение 9). Проверката преди записа не стига: два
    /// едновременни записа с един адрес минават и двата, а уникалният индекс
    /// пуска само първия. Тогава адрес от заглавието опитва следващата
    /// наставка, а написаният на ръка е 409.
    ///
    /// Смяната на адреса пише 301 само за публикация, която някога е била навън.
    /// </summary>
    private async Task<(string Kod, string Tekst)?> ZapishiSAdresAsync(
        BlogPost publikaciya,
        BlogSlugRequest iskan,
        string? starAdres,
        CancellationToken cancellationToken)
    {
        var zaet = await BlogAdresi.ZapishiAsync(
            _context,
            () => _context.BlogPosts.AsNoTracking().Where(red => red.Id != publikaciya.Id).Select(red => red.Slug),
            iskan,
            async adres =>
            {
                publikaciya.Slug = adres;

                if (starAdres is not null
                    && !string.Equals(starAdres, adres, StringComparison.Ordinal)
                    && publikaciya.PublishedAt is not null)
                {
                    await _prenasochvaniya.WriteAsync(
                        PublicPaths.BlogPost(starAdres),
                        PublicPaths.BlogPost(adres),
                        UrlRedirect.ReasonBlogPostSlug,
                        cancellationToken: cancellationToken);
                }
            },
            _logger,
            cancellationToken);

        return zaet is null ? null : ("blog_post.slug_taken", ZaetAdres(zaet));
    }

    private static string ZaetAdres(string adres) =>
        $"Краткото име „{adres}“ вече е заето от друга публикация.";

    /// <summary>
    /// Общото на трите масови действия (Р174): една заявка, един запис, отчет
    /// за пропуснатите. `deystvie` връща причината за пропуск или `null`.
    /// </summary>
    private async Task<BlogBulkResult> MasovoAsync(
        BlogIdsRequest request,
        Func<BlogPost, string?> deystvie,
        CancellationToken cancellationToken)
    {
        var iskani = request.Ids.Distinct().ToList();

        var namereni = await _context.BlogPosts
            .Where(red => iskani.Contains(red.Id))
            .ToListAsync(cancellationToken);

        var propusnati = iskani
            .Where(id => namereni.TrueForAll(red => red.Id != id))
            .Select(id => new BlogBulkSkipped(id, string.Empty, NyamaYa))
            .ToList();

        var uspeli = 0;

        foreach (var publikaciya in namereni)
        {
            if (deystvie(publikaciya) is { } prichina)
            {
                propusnati.Add(new BlogBulkSkipped(publikaciya.Id, publikaciya.Title, prichina));
            }
            else
            {
                uspeli++;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        return new BlogBulkResult(uspeli, propusnati);
    }
}
