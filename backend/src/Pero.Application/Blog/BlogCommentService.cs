using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Seo;
using Pero.Domain.Audit;
using Pero.Domain.Blog;

namespace Pero.Application.Blog;

/// <summary>
/// Коментарите (задача „Блог“, Етап 6). Коментира само влязъл човек и всеки
/// коментар чака преглед (решение 12); чужд коментар не се редактира, само се
/// показва или не (решение 13). Смяната на състояние, изтриването и отговорът
/// са изрични редове в дневника — без текста и без името.
/// </summary>
public class BlogCommentService : IBlogCommentService
{
    private const string NyamaGo = "Няма такъв коментар.";

    private readonly IPeroDbContext _context;
    private readonly ICurrentUser _tekusht;
    private readonly IDateTime _chasovnik;
    private readonly IAuditLog _dnevnik;
    private readonly ISeoSettingsService _nastroyki;

    public BlogCommentService(
        IPeroDbContext context,
        ICurrentUser tekusht,
        IDateTime chasovnik,
        IAuditLog dnevnik,
        ISeoSettingsService nastroyki)
    {
        _context = context;
        _tekusht = tekusht;
        _chasovnik = chasovnik;
        _dnevnik = dnevnik;
        _nastroyki = nastroyki;
    }

    // --- Магазинът -------------------------------------------------------------

    public async Task<Result<PagedResult<BlogCommentView>>> ListAsync(
        string slug,
        int page,
        CancellationToken cancellationToken = default)
    {
        var statiya = await _context.BlogPosts
            .AsNoTracking()
            .Where(red => red.Slug == slug)
            .Select(red => new { red.Id, red.Status, red.PublishedAt })
            .FirstOrDefaultAsync(cancellationToken);

        // Коментарите са на страницата на статията: където тя не се вижда, не се
        // виждат и те — същите отговори като `BlogArticleService.PageAsync`.
        if (statiya is null || !BlogPostStatusRules.VMagazina(statiya.Status))
        {
            return Result<PagedResult<BlogCommentView>>.Failure(
                statiya is not null && BlogPostStatusRules.IsWithdrawn(statiya.Status, statiya.PublishedAt)
                    ? "blog.article_withdrawn"
                    : "blog.article_not_found",
                BlogArticleService.NyamaYa);
        }

        var stranica = Math.Max(1, page);
        var gorni = _context.BlogComments
            .AsNoTracking()
            .Where(red => red.BlogPostId == statiya.Id && red.ParentId == null && red.Status == BlogCommentStatus.Approved);

        var obshto = await gorni.CountAsync(cancellationToken);

        // Горните — от най-новия; отговорите — от най-стария (6.1).
        var redove = await gorni
            .OrderByDescending(red => red.CreatedAt)
            .ThenByDescending(red => red.Id)
            .Skip((stranica - 1) * BlogLimits.CommentsPageSize)
            .Take(BlogLimits.CommentsPageSize)
            .Select(red => new { red.Id, red.AuthorName, red.IsShop, red.Body, red.CreatedAt })
            .ToListAsync(cancellationToken);

        var idta = redove.Select(red => red.Id).ToList();

        var otgovori = await _context.BlogComments
            .AsNoTracking()
            .Where(red => red.ParentId != null && idta.Contains(red.ParentId.Value) && red.Status == BlogCommentStatus.Approved)
            .OrderBy(red => red.CreatedAt)
            .ThenBy(red => red.Id)
            .Select(red => new { ParentId = red.ParentId!.Value, red.Id, red.AuthorName, red.IsShop, red.Body, red.CreatedAt })
            .ToListAsync(cancellationToken);

        var poGoren = otgovori.ToLookup(red => red.ParentId);

        return Result<PagedResult<BlogCommentView>>.Success(new PagedResult<BlogCommentView>(
            redove
                .Select(red => new BlogCommentView(
                    red.Id,
                    red.AuthorName,
                    red.IsShop,
                    red.Body,
                    red.CreatedAt,
                    poGoren[red.Id]
                        .Select(otgovor => new BlogCommentReplyView(
                            otgovor.Id, otgovor.AuthorName, otgovor.IsShop, otgovor.Body, otgovor.CreatedAt))
                        .ToList()))
                .ToList(),
            stranica,
            BlogLimits.CommentsPageSize,
            obshto));
    }

    public async Task<Result<BlogCommentCreated>> CreateAsync(
        string slug,
        BlogCommentCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_tekusht.UserId is not { } chovek)
        {
            return Result<BlogCommentCreated>.Failure("auth.required", "Влез в профила си, за да коментираш.");
        }

        var statiya = await _context.BlogPosts
            .AsNoTracking()
            .Where(red => red.Slug == slug)
            .Select(red => new { red.Id, red.Status, red.CommentsEnabled })
            .FirstOrDefaultAsync(cancellationToken);

        if (statiya is null)
        {
            return Result<BlogCommentCreated>.Failure("blog.article_not_found", BlogArticleService.NyamaYa);
        }

        // Само под публикувана статия с разрешена дискусия (6.1): черновата се
        // отваря за преглед, но там никой не бива да пише.
        if (statiya.Status != BlogPostStatus.Published || !statiya.CommentsEnabled)
        {
            return Result<BlogCommentCreated>.Failure(
                "blog_comment.closed", "Коментарите към тази статия са затворени.");
        }

        var profil = await _context.Users
            .AsNoTracking()
            .Where(red => red.Id == chovek)
            .Select(red => new { red.FirstName, red.LastName })
            .FirstOrDefaultAsync(cancellationToken);

        // Името е от профила (решение 14: никога потребителското име); написаното
        // в заявката важи само ако профилът няма собствено име.
        var ime = CommentAuthor.Ime(profil?.FirstName, profil?.LastName) ?? CommentAuthor.OtZayavkata(request.Name);

        if (ime is null)
        {
            return Result<BlogCommentCreated>.Failure(
                "blog_comment.name_required", "Напиши име, което да се вижда над коментара.");
        }

        var tekst = BlogCommentText.Izchisti(request.Body);

        if (tekst.Length < BlogLimits.CommentMin || tekst.Length > BlogLimits.CommentMax)
        {
            return Result<BlogCommentCreated>.Failure(
                "blog_comment.body_invalid",
                $"Коментарът е от {BlogLimits.CommentMin} до {BlogLimits.CommentMax} знака.");
        }

        if (request.ParentId is { } roditel
            && !await _context.BlogComments.AnyAsync(
                red => red.Id == roditel
                    && red.BlogPostId == statiya.Id
                    && red.ParentId == null
                    && red.Status == BlogCommentStatus.Approved,
                cancellationToken))
        {
            return Result<BlogCommentCreated>.Failure(
                "blog_comment.parent_invalid", "Отговаря се само на видим коментар под същата статия.");
        }

        var ot = _chasovnik.Now - BlogLimits.CommentDuplicateWindow;

        if (await _context.BlogComments.AnyAsync(
                red => red.UserId == chovek && red.BlogPostId == statiya.Id && red.Body == tekst && red.CreatedAt >= ot,
                cancellationToken))
        {
            return Result<BlogCommentCreated>.Failure(
                "blog_comment.duplicate", "Този коментар вече е изпратен. Ще се появи, след като го прегледаме.");
        }

        _context.BlogComments.Add(new BlogComment
        {
            Id = Guid.CreateVersion7(),
            BlogPostId = statiya.Id,
            ParentId = request.ParentId,
            UserId = chovek,
            AuthorName = ime,
            IsShop = false,
            Body = tekst,
            Status = BlogCommentStatus.Pending,
        });

        await _context.SaveChangesAsync(cancellationToken);

        return Result<BlogCommentCreated>.Success(new BlogCommentCreated(BlogCommentStatus.Pending.ToString()));
    }

    // --- Панелът ---------------------------------------------------------------

    public async Task<PagedResult<BlogCommentRow>> SearchAsync(
        BlogCommentQuery query,
        CancellationToken cancellationToken = default)
    {
        var zapitvane = _context.BlogComments.AsNoTracking();

        if (query.PostId is { } publikaciya)
        {
            zapitvane = zapitvane.Where(red => red.BlogPostId == publikaciya);
        }

        zapitvane = Enum.TryParse<BlogCommentStatus>(query.Status, ignoreCase: false, out var status)
            && Enum.IsDefined(status)
            ? zapitvane.Where(red => red.Status == status)
            : zapitvane.Where(red => red.Status == BlogCommentStatus.Pending || red.Status == BlogCommentStatus.Approved);

        // До 200 знака: по-дългото не е дума за търсене (и не бива да влиза в `LIKE` цяло).
        var tarsene = query.Search?.Trim();

        if (tarsene is { Length: > BlogLimits.TitleMax })
        {
            tarsene = tarsene[..BlogLimits.TitleMax];
        }

        if (!string.IsNullOrEmpty(tarsene))
        {
            zapitvane = zapitvane.Where(red => red.Body.Contains(tarsene) || red.AuthorName.Contains(tarsene));
        }

        var obshto = await zapitvane.CountAsync(cancellationToken);
        var stranica = Math.Max(1, query.Page);
        var broy = Math.Clamp(query.PageSize, 1, 100);

        var redove = await Redove(zapitvane
                .OrderByDescending(red => red.CreatedAt)
                .ThenByDescending(red => red.Id)
                .Skip((stranica - 1) * broy)
                .Take(broy))
            .ToListAsync(cancellationToken);

        return new PagedResult<BlogCommentRow>(redove, stranica, broy, obshto);
    }

    public async Task<BlogCommentCounts> CountsAsync(Guid? postId, CancellationToken cancellationToken = default)
    {
        var zapitvane = _context.BlogComments.AsNoTracking();

        if (postId is { } publikaciya)
        {
            zapitvane = zapitvane.Where(red => red.BlogPostId == publikaciya);
        }

        // Една заявка: отделните броения виждат базата в различни мигове.
        var poStatus = await zapitvane
            .GroupBy(red => red.Status)
            .Select(grupa => new { Status = grupa.Key, Broy = grupa.Count() })
            .ToDictionaryAsync(red => red.Status, red => red.Broy, cancellationToken);

        var chakashti = poStatus.GetValueOrDefault(BlogCommentStatus.Pending);
        var odobreni = poStatus.GetValueOrDefault(BlogCommentStatus.Approved);

        return new BlogCommentCounts(
            chakashti + odobreni,
            chakashti,
            odobreni,
            poStatus.GetValueOrDefault(BlogCommentStatus.Spam),
            poStatus.GetValueOrDefault(BlogCommentStatus.Trashed));
    }

    public async Task<Result<BlogBulkResult>> SetStatusAsync(
        BlogCommentStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<BlogCommentStatus>(request.Status, ignoreCase: false, out var kam) || !Enum.IsDefined(kam))
        {
            return Result<BlogBulkResult>.Failure("blog_comment.status_invalid", "Непознато състояние на коментар.");
        }

        var idta = request.Ids.Distinct().ToList();
        var komentari = await _context.BlogComments
            .Where(red => idta.Contains(red.Id))
            .ToDictionaryAsync(red => red.Id, cancellationToken);

        var uspeli = 0;
        var propusnati = new List<BlogBulkSkipped>();

        foreach (var id in idta)
        {
            if (!komentari.TryGetValue(id, out var komentar))
            {
                propusnati.Add(new BlogBulkSkipped(id, string.Empty, NyamaGo));
                continue;
            }

            if (!BlogCommentRules.Mozhe(komentar.Status, kam))
            {
                propusnati.Add(new BlogBulkSkipped(id, komentar.AuthorName, BlogCommentRules.Otkaz(komentar.Status, kam)));
                continue;
            }

            Smeni(komentar, kam);
            uspeli++;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<BlogBulkResult>.Success(new BlogBulkResult(uspeli, propusnati));
    }

    public async Task<Result<BlogCommentRow>> ReplyAsync(
        Guid id,
        BlogCommentReplyRequest request,
        CancellationToken cancellationToken = default)
    {
        var komentar = await _context.BlogComments.FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (komentar is null)
        {
            return Result<BlogCommentRow>.Failure("blog_comment.not_found", NyamaGo);
        }

        // Отговор на отговор се закача за същия горен коментар (решение 12).
        var goren = komentar.ParentId is { } roditel
            ? await _context.BlogComments.FirstOrDefaultAsync(red => red.Id == roditel, cancellationToken) ?? komentar
            : komentar;

        if (Izhvarlen(komentar) || Izhvarlen(goren))
        {
            return Result<BlogCommentRow>.Failure(
                "blog_comment.reply_invalid",
                "На коментар в спама или в кошчето не се отговаря. Първо го върни в „Чакащи“.");
        }

        var tekst = BlogCommentText.Izchisti(request.Body);

        if (tekst.Length < BlogLimits.CommentMin || tekst.Length > BlogLimits.CommentMax)
        {
            return Result<BlogCommentRow>.Failure(
                "blog_comment.body_invalid",
                $"Отговорът е от {BlogLimits.CommentMin} до {BlogLimits.CommentMax} знака.");
        }

        // Отговорът одобрява чакащия (6.1): отговор под невидим въпрос не би се
        // видял. Одобрява се и горният, ако отговорът е под чакащ отговор.
        foreach (var chaka in new[] { komentar, goren }.Distinct().Where(red => red.Status == BlogCommentStatus.Pending))
        {
            Smeni(chaka, BlogCommentStatus.Approved);
        }

        var sluzhitel = await _context.Users
            .AsNoTracking()
            .Where(red => red.Id == _tekusht.UserId)
            .Select(red => new { red.FirstName, red.LastName })
            .FirstOrDefaultAsync(cancellationToken);

        var magazin = (await _nastroyki.GetAsync(cancellationToken)).Site.Name;

        var otgovor = new BlogComment
        {
            Id = Guid.CreateVersion7(),
            BlogPostId = goren.BlogPostId,
            ParentId = goren.Id,
            UserId = _tekusht.UserId,
            AuthorName = CommentAuthor.OtZayavkata(BlogAuthor.ImeVMagazina(sluzhitel?.FirstName, sluzhitel?.LastName, magazin)) ?? magazin,
            IsShop = true,
            Body = tekst,
            Status = BlogCommentStatus.Approved,
            ApprovedAt = _chasovnik.Now,
        };

        _context.BlogComments.Add(otgovor);

        _dnevnik.Add(
            AuditActions.BlogCommentReplied,
            BlogComment.AuditType,
            otgovor.Id.ToString(),
            new { Publikaciya = goren.BlogPostId, Na = komentar.Id, Goren = goren.Id });

        await _context.SaveChangesAsync(cancellationToken);

        var red = await Redove(_context.BlogComments.AsNoTracking().Where(red => red.Id == otgovor.Id))
            .SingleAsync(cancellationToken);

        return Result<BlogCommentRow>.Success(red);
    }

    public async Task<BlogBulkResult> DeleteAsync(BlogIdsRequest request, CancellationToken cancellationToken = default)
    {
        var idta = request.Ids.Distinct().ToList();
        var komentari = await _context.BlogComments
            .Where(red => idta.Contains(red.Id))
            .ToDictionaryAsync(red => red.Id, cancellationToken);

        // Отговорите на всички горни наведнъж: трият се с горния (6.1).
        var otgovori = await _context.BlogComments
            .Where(red => red.ParentId != null && idta.Contains(red.ParentId.Value))
            .ToListAsync(cancellationToken);

        var poGoren = otgovori.ToLookup(red => red.ParentId!.Value);
        var uspeli = 0;
        var propusnati = new List<BlogBulkSkipped>();
        var iztriti = new HashSet<Guid>();

        foreach (var id in idta)
        {
            if (!komentari.TryGetValue(id, out var komentar))
            {
                propusnati.Add(new BlogBulkSkipped(id, string.Empty, NyamaGo));
                continue;
            }

            if (!BlogCommentRules.MozheDaSeIztrie(komentar.Status))
            {
                propusnati.Add(new BlogBulkSkipped(
                    id, komentar.AuthorName, "Завинаги се трие само от „Спам“ и „Кошче“."));
                continue;
            }

            foreach (var red in poGoren[komentar.Id].Append(komentar).Where(red => iztriti.Add(red.Id)))
            {
                _dnevnik.Add(
                    AuditActions.BlogCommentDeleted,
                    BlogComment.AuditType,
                    red.Id.ToString(),
                    new { Publikaciya = red.BlogPostId, Predi = red.Status.ToString() });

                _context.BlogComments.Remove(red);
            }

            uspeli++;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return new BlogBulkResult(uspeli, propusnati);
    }

    // --- Помощници --------------------------------------------------------

    private void Smeni(BlogComment komentar, BlogCommentStatus kam)
    {
        _dnevnik.Add(
            AuditActions.BlogCommentStatusChanged,
            BlogComment.AuditType,
            komentar.Id.ToString(),
            new { Publikaciya = komentar.BlogPostId, Predi = komentar.Status.ToString(), Sled = kam.ToString() });

        komentar.Status = kam;
        komentar.ApprovedAt = kam == BlogCommentStatus.Approved ? _chasovnik.Now : null;
    }

    private static bool Izhvarlen(BlogComment komentar) =>
        komentar.Status is BlogCommentStatus.Spam or BlogCommentStatus.Trashed;

    private IQueryable<BlogCommentRow> Redove(IQueryable<BlogComment> zapitvane) =>
        zapitvane.Select(red => new BlogCommentRow(
            red.Id,
            red.AuthorName,
            red.IsShop,
            red.Body,
            red.Status.ToString(),
            red.CreatedAt,
            red.BlogPostId,
            red.BlogPost!.Title,
            red.ParentId,
            red.Parent == null ? null : red.Parent.AuthorName,
            _context.BlogComments.Count(otgovor => otgovor.ParentId == red.Id)));
}
