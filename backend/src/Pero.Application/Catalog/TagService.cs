using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Seo;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Media;
using Pero.Domain.Seo;

namespace Pero.Application.Catalog;

/// <summary>
/// Таговете — третата ос: намерението. Решение Р21: един контролер и една
/// таблица за четирите вида, защото се държат еднакво и се различават само по
/// мястото, където се показват.
/// </summary>
public class TagService : ITagService
{
    private readonly IPeroDbContext _context;
    private readonly IRedirectWriter _prenasochvaniya;
    private readonly ILogger<TagService> _logger;

    public TagService(
        IPeroDbContext context,
        IRedirectWriter prenasochvaniya,
        ILogger<TagService> logger)
    {
        _context = context;
        _prenasochvaniya = prenasochvaniya;
        _logger = logger;
    }

    public async Task<PagedResult<TagListItem>> SearchAsync(
        TagQuery query,
        CancellationToken cancellationToken = default)
    {
        var tagove = _context.Tags.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var tarsene = $"%{query.Search.Trim()}%";

            tagove = tagove.Where(tag =>
                EF.Functions.Like(tag.Name, tarsene)
                || EF.Functions.Like(tag.Slug, tarsene));
        }

        if (!string.IsNullOrWhiteSpace(query.Kind)
            && Enum.TryParse<TagKind>(query.Kind, ignoreCase: true, out var vid))
        {
            tagove = tagove.Where(tag => tag.Kind == vid);
        }

        if (query.IsActive is { } aktivni)
        {
            tagove = tagove.Where(tag => tag.IsActive == aktivni);
        }

        var obshto = await tagove.CountAsync(cancellationToken);

        // Анонимен тип, после `ToString()` в паметта — както в библиотеката
        // от Етап 2. Видът е enum с преобразуване към низ; дали `ToString()`
        // се превежда в SQL зависи от доставчика, а няма за какво да се
        // разчита на това.
        var stranica = await Podredi(tagove, query)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(tag => new
            {
                tag.Id,
                tag.Kind,
                tag.Name,
                tag.Slug,
                tag.ImageMediaAssetId,
                tag.SortOrder,
                tag.IsActive,
                tag.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        var redove = stranica
            .Select(tag => new TagListItem(
                tag.Id,
                tag.Kind.ToString(),
                tag.Name,
                tag.Slug,
                tag.ImageMediaAssetId,
                tag.SortOrder,
                tag.IsActive,
                tag.CreatedAt))
            .ToList();

        return new PagedResult<TagListItem>(redove, query.Page, query.PageSize, obshto);
    }

    public async Task<Result<TagDetail>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var tag = await _context.Tags
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        return tag is null
            ? Result<TagDetail>.Failure("tag.not_found", "Няма такъв таг.")
            : Result<TagDetail>.Success(Podroben(tag));
    }

    public async Task<Result<TagDetail>> CreateAsync(
        TagCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        // Видът минава през валидатора, значи стигне ли дотук, се разбора.
        var vid = Enum.Parse<TagKind>(request.Kind, ignoreCase: true);

        var snimka = await ProveriSnimkaAsync(request.ImageMediaAssetId, cancellationToken);

        if (snimka is not null)
        {
            return Result<TagDetail>.Failure(snimka.Value.Kod, snimka.Value.Greshka);
        }

        var slug = Slug.Create(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);

        if (await SlugEZaetAsync(vid, slug, null, cancellationToken))
        {
            return Result<TagDetail>.Failure("taxonomy.slug_taken", ZaetSaobshtenie(vid, slug));
        }

        var id = Guid.CreateVersion7();

        var tag = new Tag
        {
            Id = id,
            Kind = vid,
            Name = request.Name.Trim(),
            Slug = slug,
            Description = Prazno(request.Description),
            MetaTitle = Prazno(request.MetaTitle),
            MetaDescription = Prazno(request.MetaDescription),
            ImageMediaAssetId = request.ImageMediaAssetId,
            SortOrder = await SledvashtaPoziciyaAsync(vid, cancellationToken),
            IsActive = request.IsActive,
        };

        _context.Tags.Add(tag);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            if (await SlugEZaetAsync(vid, slug, id, cancellationToken))
            {
                _logger.LogWarning(greshka, "Два тага {Vid} с адрес {Slug}", vid, slug);

                return Result<TagDetail>.Failure("taxonomy.slug_taken", ZaetSaobshtenie(vid, slug));
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<TagDetail>> UpdateAsync(
        Guid id,
        TagUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var tag = await _context.Tags.FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (tag is null)
        {
            return Result<TagDetail>.Failure("tag.not_found", "Няма такъв таг.");
        }

        var snimka = await ProveriSnimkaAsync(request.ImageMediaAssetId, cancellationToken);

        if (snimka is not null)
        {
            return Result<TagDetail>.Failure(snimka.Value.Kod, snimka.Value.Greshka);
        }

        var starVid = tag.Kind;
        var starSlug = tag.Slug;

        var novVid = Enum.Parse<TagKind>(request.Kind, ignoreCase: true);

        var novSlug = string.IsNullOrWhiteSpace(request.Slug)
            ? starSlug
            : Slug.Create(request.Slug);

        // Видът и адресът се проверяват заедно: адресът носи вида, значи
        // смяната на който и да е от двата е смяна на публичния адрес.
        if (novVid != starVid || !string.Equals(novSlug, starSlug, StringComparison.Ordinal))
        {
            if (await SlugEZaetAsync(novVid, novSlug, id, cancellationToken))
            {
                return Result<TagDetail>.Failure(
                    "taxonomy.slug_taken", ZaetSaobshtenie(novVid, novSlug));
            }

            var starAdres = PublicPaths.Tag(starVid, starSlug);
            var novAdres = PublicPaths.Tag(novVid, novSlug);

            // Свободните етикети нямат страница: няма откъде и накъде да се
            // пренасочва. Същото важи и ако тагът става свободен — тогава
            // старият адрес просто спира да съществува, а пренасочване към
            // нищо е по-лошо от 404.
            if (starAdres is not null && novAdres is not null)
            {
                await _prenasochvaniya.WriteAsync(
                    starAdres, novAdres, UrlRedirect.ReasonTagSlug, cancellationToken: cancellationToken);
            }
        }

        tag.Kind = novVid;
        tag.Name = request.Name.Trim();
        tag.Slug = novSlug;
        tag.Description = Prazno(request.Description);
        tag.MetaTitle = Prazno(request.MetaTitle);
        tag.MetaDescription = Prazno(request.MetaDescription);
        tag.ImageMediaAssetId = request.ImageMediaAssetId;
        tag.SortOrder = request.SortOrder ?? tag.SortOrder;
        tag.IsActive = request.IsActive;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            if (await SlugEZaetAsync(novVid, novSlug, id, cancellationToken))
            {
                _logger.LogWarning(greshka, "Два тага {Vid} с адрес {Slug}", novVid, novSlug);

                return Result<TagDetail>.Failure(
                    "taxonomy.slug_taken", ZaetSaobshtenie(novVid, novSlug));
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<bool>> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var tag = await _context.Tags.FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (tag is null)
        {
            return Result<bool>.Failure("tag.not_found", "Няма такъв таг.");
        }

        // Тагът няма деца. Връзката с продуктите е много-към-много и се маха
        // заедно с тага — затова и проверката за продукти в Етап 5 ще е
        // предупреждение („този таг е на 14 продукта“), не отказ: тагът не
        // държи продукта, само го описва.
        _context.Tags.Remove(tag);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    private static IQueryable<Tag> Podredi(IQueryable<Tag> tagove, TagQuery query) =>
        query.Sort switch
        {
            TagSortFields.Name => PoKlyuch(tagove, tag => tag.Name, query.Desc),
            TagSortFields.Slug => PoKlyuch(tagove, tag => tag.Slug, query.Desc),
            TagSortFields.Kind => PoKlyuch(tagove, tag => tag.Kind, query.Desc),
            TagSortFields.SortOrder => PoKlyuch(tagove, tag => tag.SortOrder, query.Desc),
            TagSortFields.CreatedAt => PoKlyuch(tagove, tag => tag.CreatedAt, query.Desc),

            // Празно: по вид, после по ръчната подредба — така таблицата
            // изглежда като екрана, в който таговете са групирани по вид.
            // Видът се пази като низ, значи групите излизат по азбучен ред на
            // английското име, а не по реда на enum-а. Групирането е онова,
            // което има значение тук.
            _ => tagove
                .OrderBy(tag => tag.Kind)
                .ThenBy(tag => tag.SortOrder)
                .ThenBy(tag => tag.Name)
                .ThenBy(tag => tag.Id),
        };

    private static IQueryable<Tag> PoKlyuch<TKlyuch>(
        IQueryable<Tag> tagove,
        Expression<Func<Tag, TKlyuch>> klyuch,
        bool obratno) =>
        (obratno ? tagove.OrderByDescending(klyuch) : tagove.OrderBy(klyuch))
            .ThenBy(tag => tag.Id);

    private async Task<int> SledvashtaPoziciyaAsync(TagKind vid, CancellationToken cancellationToken)
    {
        var posleden = await _context.Tags
            .Where(tag => tag.Kind == vid)
            .Select(tag => (int?)tag.SortOrder)
            .MaxAsync(cancellationToken);

        return (posleden ?? -1) + 1;
    }

    private Task<bool> SlugEZaetAsync(
        TagKind vid,
        string slug,
        Guid? izklyuchi,
        CancellationToken cancellationToken)
    {
        var zapitvane = _context.Tags.Where(tag => tag.Kind == vid && tag.Slug == slug);

        if (izklyuchi is { } id)
        {
            zapitvane = zapitvane.Where(tag => tag.Id != id);
        }

        return zapitvane.AnyAsync(cancellationToken);
    }

    private async Task<(string Kod, string Greshka)?> ProveriSnimkaAsync(
        Guid? idNaSnimka,
        CancellationToken cancellationToken)
    {
        if (idNaSnimka is not { } id)
        {
            return null;
        }

        // И видът, не само съществуването: в библиотеката има и PDF (Р183).
        var ima = await _context.MediaAssets.AnyAsync(
            red => red.Id == id && red.Kind == MediaKind.Image, cancellationToken);

        return ima ? null : ("media.not_found", "Избраната снимка я няма в библиотеката.");
    }

    private static TagDetail Podroben(Tag tag) => new(
        tag.Id,
        tag.Kind.ToString(),
        tag.Name,
        tag.Slug,
        PublicPaths.Tag(tag.Kind, tag.Slug),
        tag.Description,
        tag.MetaTitle,
        tag.MetaDescription,
        tag.ImageMediaAssetId,
        tag.SortOrder,
        tag.IsActive,
        tag.CreatedAt,
        tag.UpdatedAt);

    private static string ZaetSaobshtenie(TagKind vid, string slug) =>
        $"Вече има таг от вид „{vid}“ с адрес „{slug}“.";

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();
}
