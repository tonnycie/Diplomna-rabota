using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Blog;

namespace Pero.Application.Blog;

public class BlogCategoryService : IBlogCategoryService
{
    private const string NyamaYa = "Няма такава категория.";

    private readonly IPeroDbContext _context;
    private readonly ILogger<BlogCategoryService> _logger;

    public BlogCategoryService(IPeroDbContext context, ILogger<BlogCategoryService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<IReadOnlyList<BlogCategoryRow>> ListAsync(
        string? search,
        CancellationToken cancellationToken = default)
    {
        var redove = await _context.BlogCategories
            .AsNoTracking()
            .Select(kategoriya => new
            {
                kategoriya.Id,
                kategoriya.ParentId,
                kategoriya.Name,
                kategoriya.Slug,
                kategoriya.Description,

                // Закачените направо, извън кошчето (2.2).
                Broy = _context.BlogPostCategories.Count(vrazka =>
                    vrazka.BlogCategoryId == kategoriya.Id
                    && vrazka.BlogPost!.Status != BlogPostStatus.Trashed),
            })
            .ToListAsync(cancellationToken);

        var poId = redove.ToDictionary(red => red.Id);

        var podredeni = BlogCategoryTree
            .Podredi(redove.Select(red => new BlogTermNode(red.Id, red.ParentId, red.Name)))
            .Select(red =>
            {
                var danni = poId[red.Node.Id];

                return new BlogCategoryRow(
                    danni.Id, danni.ParentId, danni.Name, danni.Slug, danni.Description, red.Depth, danni.Broy);
            });

        var tarsene = search?.Trim();

        // В паметта: редовете са вече тук. Резултатът е плосък — дете съвпада и
        // без родителя си.
        if (!string.IsNullOrEmpty(tarsene))
        {
            podredeni = podredeni.Where(red => red.Name.Contains(tarsene, StringComparison.CurrentCultureIgnoreCase));
        }

        return podredeni.ToList();
    }

    public async Task<Result<BlogCategoryRow>> CreateAsync(
        BlogCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        var vsichki = await VazliAsync(cancellationToken);

        if (ProveriRoditelya(vsichki, null, request.ParentId) is { } otkaz)
        {
            return Result<BlogCategoryRow>.Failure(otkaz.Kod, otkaz.Tekst);
        }

        var kategoriya = new BlogCategory
        {
            Id = Guid.CreateVersion7(),
            Name = request.Name.Trim(),
            Description = Prazno(request.Description),
            ParentId = request.ParentId,
        };

        _context.BlogCategories.Add(kategoriya);

        return await ZapishiAsync(kategoriya, request, cancellationToken);
    }

    public async Task<Result<BlogCategoryRow>> UpdateAsync(
        Guid id,
        BlogCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        var kategoriya = await _context.BlogCategories.FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (kategoriya is null)
        {
            return Result<BlogCategoryRow>.Failure("blog_category.not_found", NyamaYa);
        }

        var vsichki = await VazliAsync(cancellationToken);

        if (ProveriRoditelya(vsichki, id, request.ParentId) is { } otkaz)
        {
            return Result<BlogCategoryRow>.Failure(otkaz.Kod, otkaz.Tekst);
        }

        kategoriya.Name = request.Name.Trim();
        kategoriya.Description = Prazno(request.Description);
        kategoriya.ParentId = request.ParentId;

        return await ZapishiAsync(kategoriya, request, cancellationToken);
    }

    public async Task<BlogBulkResult> DeleteAsync(
        BlogIdsRequest request,
        CancellationToken cancellationToken = default)
    {
        var iskani = request.Ids.Distinct().ToHashSet();
        var vsichki = await _context.BlogCategories.ToListAsync(cancellationToken);
        var vazli = vsichki.Select(red => new BlogTermNode(red.Id, red.ParentId, red.Name)).ToList();

        var iztriti = vsichki.Where(red => iskani.Contains(red.Id)).ToList();
        var idtaNaIztritite = iztriti.Select(red => red.Id).ToHashSet();

        var propusnati = iskani
            .Where(id => !idtaNaIztritite.Contains(id))
            .Select(id => new BlogBulkSkipped(id, string.Empty, NyamaYa))
            .ToList();

        if (iztriti.Count == 0)
        {
            return new BlogBulkResult(0, propusnati);
        }

        // Една транзакция: първо децата се качват (родителят им е `Restrict`),
        // после термините падат заедно с връзките си (`Cascade`).
        await using var tranzakciya = await _context.BeginTransactionAsync(cancellationToken);

        foreach (var dete in vsichki.Where(red => red.ParentId is { } roditel
            && idtaNaIztritite.Contains(roditel)
            && !idtaNaIztritite.Contains(red.Id)))
        {
            dete.ParentId = BlogCategoryTree.RoditelSledIztrivane(vazli, dete.Id, idtaNaIztritite);
        }

        await _context.SaveChangesAsync(cancellationToken);

        _context.BlogCategories.RemoveRange(iztriti);

        await _context.SaveChangesAsync(cancellationToken);
        await tranzakciya.CommitAsync(cancellationToken);

        return new BlogBulkResult(iztriti.Count, propusnati);
    }

    private async Task<List<BlogTermNode>> VazliAsync(CancellationToken cancellationToken) =>
        await _context.BlogCategories
            .AsNoTracking()
            .Select(red => new BlogTermNode(red.Id, red.ParentId, red.Name))
            .ToListAsync(cancellationToken);

    /// <summary>Родителят да съществува, да не прави кръг и да не минава трите нива.</summary>
    private static (string Kod, string Tekst)? ProveriRoditelya(
        List<BlogTermNode> vsichki,
        Guid? id,
        Guid? roditel)
    {
        if (roditel is { } idNaRoditelya && vsichki.TrueForAll(vazel => vazel.Id != idNaRoditelya))
        {
            return ("blog_category.not_found", "Родителската категория я няма.");
        }

        if (id is { } sega && BlogCategoryTree.EKrag(vsichki, sega, roditel))
        {
            return ("blog_category.cycle", "Категория не може да е под себе си или под своя подкатегория.");
        }

        if (BlogCategoryTree.PrevishavaDalbochinata(vsichki, id, roditel))
        {
            return ("blog_category.depth_limit", $"Категориите на блога стигат до {BlogLimits.CategoryDepth} нива.");
        }

        return null;
    }

    private async Task<Result<BlogCategoryRow>> ZapishiAsync(
        BlogCategory kategoriya,
        BlogCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var zaet = await BlogAdresi.ZapishiAsync(
            _context,
            () => _context.BlogCategories.AsNoTracking().Where(red => red.Id != kategoriya.Id).Select(red => red.Slug),
            BlogSlug.Iskan(request.Slug, request.Name),
            adres =>
            {
                kategoriya.Slug = adres;

                return Task.CompletedTask;
            },
            _logger,
            cancellationToken);

        if (zaet is not null)
        {
            return Result<BlogCategoryRow>.Failure(
                "blog_category.slug_taken", $"Краткото име „{zaet}“ вече е заето от друга категория.");
        }

        var red = (await ListAsync(null, cancellationToken)).First(red => red.Id == kategoriya.Id);

        return Result<BlogCategoryRow>.Success(red);
    }

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();
}
