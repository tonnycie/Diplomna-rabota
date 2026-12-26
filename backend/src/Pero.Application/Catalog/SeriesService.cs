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
/// Сериите в рамките на марка. Отделна услуга от марките, но адресът ѝ зависи
/// от техния: `/marka/&lt;марка&gt;/&lt;серия&gt;`.
/// </summary>
public class SeriesService : ISeriesService
{
    private readonly IPeroDbContext _context;
    private readonly IRedirectWriter _prenasochvaniya;
    private readonly ILogger<SeriesService> _logger;

    public SeriesService(
        IPeroDbContext context,
        IRedirectWriter prenasochvaniya,
        ILogger<SeriesService> logger)
    {
        _context = context;
        _prenasochvaniya = prenasochvaniya;
        _logger = logger;
    }

    public async Task<Result<IReadOnlyList<SeriesListItem>>> ListAsync(
        Guid brandId,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Brands.AnyAsync(marka => marka.Id == brandId, cancellationToken))
        {
            return Result<IReadOnlyList<SeriesListItem>>.Failure(
                "brand.not_found", "Няма такава марка.");
        }

        var serii = await _context.ProductSeries
            .AsNoTracking()
            .Where(seriya => seriya.BrandId == brandId)
            .OrderBy(seriya => seriya.SortOrder)
            .ThenBy(seriya => seriya.Name)
            .Select(seriya => new SeriesListItem(
                seriya.Id,
                seriya.BrandId,
                seriya.Name,
                seriya.Slug,
                seriya.ImageMediaAssetId,
                seriya.SortOrder,
                seriya.IsActive,
                seriya.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<SeriesListItem>>.Success(serii);
    }

    public async Task<Result<SeriesDetail>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var seriya = await _context.ProductSeries
            .AsNoTracking()
            .Include(red => red.Brand)
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        return seriya is null
            ? Result<SeriesDetail>.Failure("series.not_found", "Няма такава серия.")
            : Result<SeriesDetail>.Success(Podrobna(seriya));
    }

    public async Task<Result<SeriesDetail>> CreateAsync(
        Guid brandId,
        SeriesCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        var marka = await _context.Brands
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == brandId, cancellationToken);

        if (marka is null)
        {
            return Result<SeriesDetail>.Failure("brand.not_found", "Няма такава марка.");
        }

        var snimka = await ProveriSnimkaAsync(request.ImageMediaAssetId, cancellationToken);

        if (snimka is not null)
        {
            return Result<SeriesDetail>.Failure(snimka.Value.Kod, snimka.Value.Greshka);
        }

        var slug = Slug.Create(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);

        if (await SlugEZaetAsync(brandId, slug, null, cancellationToken))
        {
            return Result<SeriesDetail>.Failure(
                "taxonomy.slug_taken", ZaetSaobshtenie(slug, marka.Name));
        }

        var id = Guid.CreateVersion7();

        var seriya = new ProductSeries
        {
            Id = id,
            BrandId = brandId,
            Name = request.Name.Trim(),
            Slug = slug,
            Description = Prazno(request.Description),
            MetaTitle = Prazno(request.MetaTitle),
            MetaDescription = Prazno(request.MetaDescription),
            ImageMediaAssetId = request.ImageMediaAssetId,
            SortOrder = await SledvashtaPoziciyaAsync(brandId, cancellationToken),
            IsActive = request.IsActive,
        };

        _context.ProductSeries.Add(seriya);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            if (await SlugEZaetAsync(brandId, slug, id, cancellationToken))
            {
                _logger.LogWarning(
                    greshka, "Две серии на марка {Marka} с адрес {Slug}", brandId, slug);

                return Result<SeriesDetail>.Failure(
                    "taxonomy.slug_taken", ZaetSaobshtenie(slug, marka.Name));
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<SeriesDetail>> UpdateAsync(
        Guid id,
        SeriesUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var seriya = await _context.ProductSeries
            .Include(red => red.Brand)
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (seriya is null)
        {
            return Result<SeriesDetail>.Failure("series.not_found", "Няма такава серия.");
        }

        var snimka = await ProveriSnimkaAsync(request.ImageMediaAssetId, cancellationToken);

        if (snimka is not null)
        {
            return Result<SeriesDetail>.Failure(snimka.Value.Kod, snimka.Value.Greshka);
        }

        var starSlug = seriya.Slug;

        var novSlug = string.IsNullOrWhiteSpace(request.Slug)
            ? starSlug
            : Slug.Create(request.Slug);

        if (!string.Equals(novSlug, starSlug, StringComparison.Ordinal))
        {
            if (await SlugEZaetAsync(seriya.BrandId, novSlug, id, cancellationToken))
            {
                return Result<SeriesDetail>.Failure(
                    "taxonomy.slug_taken",
                    ZaetSaobshtenie(novSlug, seriya.Brand?.Name ?? "същата марка"));
            }

            var slugNaMarkata = seriya.Brand?.Slug;

            // Адресът на серията се строи от адреса на марката. Ако марката
            // не е заредена, по-добре никакво пренасочване, отколкото запис
            // от сглобен наполовина адрес — такъв ред после сочи в нищото.
            if (slugNaMarkata is not null)
            {
                await _prenasochvaniya.WriteAsync(
                    PublicPaths.Series(slugNaMarkata, starSlug),
                    PublicPaths.Series(slugNaMarkata, novSlug),
                    UrlRedirect.ReasonSeriesSlug,
                    cancellationToken: cancellationToken);
            }
        }

        seriya.Name = request.Name.Trim();
        seriya.Slug = novSlug;
        seriya.Description = Prazno(request.Description);
        seriya.MetaTitle = Prazno(request.MetaTitle);
        seriya.MetaDescription = Prazno(request.MetaDescription);
        seriya.ImageMediaAssetId = request.ImageMediaAssetId;
        seriya.SortOrder = request.SortOrder ?? seriya.SortOrder;
        seriya.IsActive = request.IsActive;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            if (await SlugEZaetAsync(seriya.BrandId, novSlug, id, cancellationToken))
            {
                _logger.LogWarning(
                    greshka, "Две серии на марка {Marka} с адрес {Slug}", seriya.BrandId, novSlug);

                return Result<SeriesDetail>.Failure(
                    "taxonomy.slug_taken",
                    ZaetSaobshtenie(novSlug, seriya.Brand?.Name ?? "същата марка"));
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<bool>> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var seriya = await _context.ProductSeries
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (seriya is null)
        {
            return Result<bool>.Failure("series.not_found", "Няма такава серия.");
        }

        // Серията няма деца, но от Етап 5 има продукти. Серията е
        // НЕЗАДЪЛЖИТЕЛНА при продукта, затова тук би било възможно и
        // „изчисти серията на продуктите“ — отказът обаче е по-честен: кой
        // продукт в коя серия е решение на редактора, не на изтриването.
        var brayProdukti = await _context.Products
            .CountAsync(produkt => produkt.ProductSeriesId == id, cancellationToken);

        if (brayProdukti > 0)
        {
            return Result<bool>.Failure(
                "series.has_products",
                $"„{seriya.Name}“ има {brayProdukti} продукта."
                + " Премести ги в друга серия или ги остави без серия.");
        }

        _context.ProductSeries.Remove(seriya);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    private async Task<int> SledvashtaPoziciyaAsync(
        Guid brandId,
        CancellationToken cancellationToken)
    {
        var posleden = await _context.ProductSeries
            .Where(seriya => seriya.BrandId == brandId)
            .Select(seriya => (int?)seriya.SortOrder)
            .MaxAsync(cancellationToken);

        return (posleden ?? -1) + 1;
    }

    /// <summary>
    /// Уникалността е В РАМКИТЕ НА МАРКАТА, не в целия магазин — затова и
    /// индексът е върху (BrandId, Slug). „Classic“ е и на Parker, и на
    /// Waterman, и това са различни серии.
    /// </summary>
    private Task<bool> SlugEZaetAsync(
        Guid brandId,
        string slug,
        Guid? izklyuchi,
        CancellationToken cancellationToken)
    {
        var zapitvane = _context.ProductSeries
            .Where(seriya => seriya.BrandId == brandId && seriya.Slug == slug);

        if (izklyuchi is { } id)
        {
            zapitvane = zapitvane.Where(seriya => seriya.Id != id);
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

    private static SeriesDetail Podrobna(ProductSeries seriya) => new(
        seriya.Id,
        seriya.BrandId,
        seriya.Brand?.Name ?? string.Empty,
        seriya.Brand?.Slug ?? string.Empty,
        seriya.Name,
        seriya.Slug,
        seriya.Description,
        seriya.MetaTitle,
        seriya.MetaDescription,
        seriya.ImageMediaAssetId,
        seriya.SortOrder,
        seriya.IsActive,
        seriya.CreatedAt,
        seriya.UpdatedAt);

    private static string ZaetSaobshtenie(string slug, string imeNaMarkata) =>
        $"„{imeNaMarkata}“ вече има серия с адрес „{slug}“.";

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();
}
