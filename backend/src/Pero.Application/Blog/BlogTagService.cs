using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Blog;

namespace Pero.Application.Blog;

public class BlogTagService : IBlogTagService
{
    private const string NyamaGo = "Няма такъв етикет.";

    private readonly IPeroDbContext _context;
    private readonly ILogger<BlogTagService> _logger;

    public BlogTagService(IPeroDbContext context, ILogger<BlogTagService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<PagedResult<BlogTagRow>> ListAsync(
        BlogTagQuery query,
        CancellationToken cancellationToken = default)
    {
        var zapitvane = _context.BlogTags.AsNoTracking();
        var tarsene = query.Search?.Trim();

        if (!string.IsNullOrEmpty(tarsene))
        {
            zapitvane = zapitvane.Where(etiket => etiket.Name.Contains(tarsene));
        }

        var obshto = await zapitvane.CountAsync(cancellationToken);

        var redove = await Redove(zapitvane
                .OrderBy(etiket => etiket.Name)
                .ThenBy(etiket => etiket.Id)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize))
            .ToListAsync(cancellationToken);

        return new PagedResult<BlogTagRow>(redove, query.Page, query.PageSize, obshto);
    }

    public async Task<IReadOnlyList<BlogTermOption>> OptionsAsync(CancellationToken cancellationToken = default) =>
        await _context.BlogTags
            .AsNoTracking()
            .OrderBy(etiket => etiket.Name)
            .Select(etiket => new BlogTermOption(etiket.Id, etiket.Name))
            .ToListAsync(cancellationToken);

    public async Task<Result<BlogTagRow>> CreateAsync(
        BlogTagRequest request,
        CancellationToken cancellationToken = default)
    {
        var etiket = new BlogTag
        {
            Id = Guid.CreateVersion7(),
            Name = request.Name.Trim(),
            Description = Prazno(request.Description),
        };

        _context.BlogTags.Add(etiket);

        return await ZapishiAsync(etiket, request, cancellationToken);
    }

    public async Task<Result<BlogTagRow>> UpdateAsync(
        Guid id,
        BlogTagRequest request,
        CancellationToken cancellationToken = default)
    {
        var etiket = await _context.BlogTags.FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (etiket is null)
        {
            return Result<BlogTagRow>.Failure("blog_tag.not_found", NyamaGo);
        }

        etiket.Name = request.Name.Trim();
        etiket.Description = Prazno(request.Description);

        return await ZapishiAsync(etiket, request, cancellationToken);
    }

    public async Task<BlogBulkResult> DeleteAsync(
        BlogIdsRequest request,
        CancellationToken cancellationToken = default)
    {
        var iskani = request.Ids.Distinct().ToList();
        var namereni = await _context.BlogTags.Where(red => iskani.Contains(red.Id)).ToListAsync(cancellationToken);

        var propusnati = iskani
            .Where(id => namereni.TrueForAll(red => red.Id != id))
            .Select(id => new BlogBulkSkipped(id, string.Empty, NyamaGo))
            .ToList();

        // Връзките падат по каскадата; публикациите остават.
        _context.BlogTags.RemoveRange(namereni);

        await _context.SaveChangesAsync(cancellationToken);

        return new BlogBulkResult(namereni.Count, propusnati);
    }

    /// <summary>Броят са публикациите извън кошчето, закачени за етикета.</summary>
    private IQueryable<BlogTagRow> Redove(IQueryable<BlogTag> etiketi) =>
        etiketi.Select(etiket => new BlogTagRow(
            etiket.Id,
            etiket.Name,
            etiket.Slug,
            etiket.Description,
            _context.BlogPostTags.Count(vrazka =>
                vrazka.BlogTagId == etiket.Id && vrazka.BlogPost!.Status != BlogPostStatus.Trashed)));

    private async Task<Result<BlogTagRow>> ZapishiAsync(
        BlogTag etiket,
        BlogTagRequest request,
        CancellationToken cancellationToken)
    {
        var zaet = await BlogAdresi.ZapishiAsync(
            _context,
            () => _context.BlogTags.AsNoTracking().Where(red => red.Id != etiket.Id).Select(red => red.Slug),
            BlogSlug.Iskan(request.Slug, request.Name),
            adres =>
            {
                etiket.Slug = adres;

                return Task.CompletedTask;
            },
            _logger,
            cancellationToken);

        if (zaet is not null)
        {
            return Result<BlogTagRow>.Failure(
                "blog_tag.slug_taken", $"Краткото име „{zaet}“ вече е заето от друг етикет.");
        }

        return Result<BlogTagRow>.Success(
            await Redove(_context.BlogTags.AsNoTracking().Where(red => red.Id == etiket.Id)).FirstAsync(cancellationToken));
    }

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();
}
