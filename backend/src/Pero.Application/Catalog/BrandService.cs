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
/// Марките — втората ос на таксономията (решение Р20). Сериите са отделна
/// услуга, но смяната на адрес на марка минава оттук и за тях: адресът на
/// серията съдържа адреса на марката.
/// </summary>
public class BrandService : IBrandService
{
    private readonly IPeroDbContext _context;
    private readonly IRedirectWriter _prenasochvaniya;
    private readonly ILogger<BrandService> _logger;

    public BrandService(
        IPeroDbContext context,
        IRedirectWriter prenasochvaniya,
        ILogger<BrandService> logger)
    {
        _context = context;
        _prenasochvaniya = prenasochvaniya;
        _logger = logger;
    }

    public async Task<PagedResult<BrandListItem>> SearchAsync(
        BrandQuery query,
        CancellationToken cancellationToken = default)
    {
        var marki = _context.Brands.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var tarsene = $"%{query.Search.Trim()}%";

            // Like, не Contains: сравнението минава по колацията на базата,
            // която за кирилица не различава регистъра.
            marki = marki.Where(marka =>
                EF.Functions.Like(marka.Name, tarsene)
                || EF.Functions.Like(marka.Slug, tarsene));
        }

        if (query.IsActive is { } aktivni)
        {
            marki = marki.Where(marka => marka.IsActive == aktivni);
        }

        var obshto = await marki.CountAsync(cancellationToken);

        marki = Podredi(marki, query);

        var redove = await marki
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(marka => new BrandListItem(
                marka.Id,
                marka.Name,
                marka.Slug,
                marka.LogoMediaAssetId,
                marka.SortOrder,
                marka.IsActive,
                marka.Series.Count,
                marka.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<BrandListItem>(redove, query.Page, query.PageSize, obshto);
    }

    public async Task<Result<BrandDetail>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var marka = await _context.Brands
            .AsNoTracking()
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (marka is null)
        {
            return Result<BrandDetail>.Failure("brand.not_found", "Няма такава марка.");
        }

        var serii = await _context.ProductSeries
            .AsNoTracking()
            .Where(seriya => seriya.BrandId == id)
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

        return Result<BrandDetail>.Success(Podroben(marka, serii));
    }

    public async Task<Result<BrandDetail>> CreateAsync(
        BrandCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        var snimka = await ProveriSnimkaAsync(request.LogoMediaAssetId, cancellationToken);

        if (snimka is not null)
        {
            return Result<BrandDetail>.Failure(snimka.Value.Kod, snimka.Value.Greshka);
        }

        var slug = Slug.Create(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);

        if (await SlugEZaetAsync(slug, null, cancellationToken))
        {
            return Result<BrandDetail>.Failure("taxonomy.slug_taken", ZaetSaobshtenie(slug));
        }

        var id = Guid.CreateVersion7();

        var marka = new Brand
        {
            Id = id,
            Name = request.Name.Trim(),
            Slug = slug,
            Description = Prazno(request.Description),
            MetaTitle = Prazno(request.MetaTitle),
            MetaDescription = Prazno(request.MetaDescription),
            LogoMediaAssetId = request.LogoMediaAssetId,
            SortOrder = await SledvashtaPoziciyaAsync(cancellationToken),
            IsActive = request.IsActive,
        };

        _context.Brands.Add(marka);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            // Проверката преди записа не стига: две едновременни заявки с
            // един адрес минават и двете, а уникалният индекс пуска само
            // първата (решение Р26).
            if (await SlugEZaetAsync(slug, id, cancellationToken))
            {
                _logger.LogWarning(greshka, "Две марки с адрес {Slug}", slug);

                return Result<BrandDetail>.Failure("taxonomy.slug_taken", ZaetSaobshtenie(slug));
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<BrandDetail>> UpdateAsync(
        Guid id,
        BrandUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var marka = await _context.Brands
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (marka is null)
        {
            return Result<BrandDetail>.Failure("brand.not_found", "Няма такава марка.");
        }

        var snimka = await ProveriSnimkaAsync(request.LogoMediaAssetId, cancellationToken);

        if (snimka is not null)
        {
            return Result<BrandDetail>.Failure(snimka.Value.Kod, snimka.Value.Greshka);
        }

        var starSlug = marka.Slug;

        var novSlug = string.IsNullOrWhiteSpace(request.Slug)
            ? starSlug
            : Slug.Create(request.Slug);

        if (!string.Equals(novSlug, starSlug, StringComparison.Ordinal))
        {
            if (await SlugEZaetAsync(novSlug, id, cancellationToken))
            {
                return Result<BrandDetail>.Failure("taxonomy.slug_taken", ZaetSaobshtenie(novSlug));
            }

            await _prenasochvaniya.WriteAsync(
                PublicPaths.Brand(starSlug),
                PublicPaths.Brand(novSlug),
                UrlRedirect.ReasonBrandSlug,
                cancellationToken: cancellationToken);

            // Адресът на серията съдържа адреса на марката, значи всяка серия
            // също сменя адрес. Без тези редове страниците на сериите стават
            // 404 — а те са точно страниците с натрупан сигнал: „Parker
            // Sonnet“ се търси повече от „Parker“.
            var seriyniSlugove = await _context.ProductSeries
                .Where(seriya => seriya.BrandId == id)
                .Select(seriya => seriya.Slug)
                .ToListAsync(cancellationToken);

            foreach (var slugNaSeriya in seriyniSlugove)
            {
                await _prenasochvaniya.WriteAsync(
                    PublicPaths.Series(starSlug, slugNaSeriya),
                    PublicPaths.Series(novSlug, slugNaSeriya),
                    UrlRedirect.ReasonBrandSlug,
                    cancellationToken: cancellationToken);
            }
        }

        marka.Name = request.Name.Trim();
        marka.Slug = novSlug;
        marka.Description = Prazno(request.Description);
        marka.MetaTitle = Prazno(request.MetaTitle);
        marka.MetaDescription = Prazno(request.MetaDescription);
        marka.LogoMediaAssetId = request.LogoMediaAssetId;
        marka.SortOrder = request.SortOrder ?? marka.SortOrder;
        marka.IsActive = request.IsActive;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException greshka)
        {
            if (await SlugEZaetAsync(novSlug, id, cancellationToken))
            {
                _logger.LogWarning(greshka, "Две марки с адрес {Slug}", novSlug);

                return Result<BrandDetail>.Failure("taxonomy.slug_taken", ZaetSaobshtenie(novSlug));
            }

            throw;
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<bool>> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var marka = await _context.Brands
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (marka is null)
        {
            return Result<bool>.Failure("brand.not_found", "Няма такава марка.");
        }

        // Същото съображение като при категориите (решение Р24): чуждият ключ
        // е Restrict, значи базата би отказала изтриването с грешка, която
        // панелът не може да обясни. По-добре разбираем отказ.
        //
        var braySerii = await _context.ProductSeries
            .CountAsync(seriya => seriya.BrandId == id, cancellationToken);

        if (braySerii > 0)
        {
            return Result<bool>.Failure(
                "brand.has_series",
                $"„{marka.Name}“ има {braySerii} серии. Изтрий първо тях или скрий марката.");
        }

        // Етап 5: продукт без марка не съществува (чуждият ключ е
        // задължителен), затова марка с продукти не се трие. Броят се и
        // връзките (Р229): продукт може да носи марката и без тя да му е
        // основната, а изтриването би го свалило от страницата ѝ.
        var brayProdukti = await _context.Products
            .CountAsync(produkt => produkt.BrandId == id
                || _context.ProductBrands.Any(vrazka =>
                    vrazka.ProductId == produkt.Id && vrazka.BrandId == id),
                cancellationToken);

        if (brayProdukti > 0)
        {
            return Result<bool>.Failure(
                "brand.has_products",
                $"„{marka.Name}“ има {brayProdukti} продукта."
                + " Премести ги на друга марка или скрий тази.");
        }

        _context.Brands.Remove(marka);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    /// <summary>
    /// Подредбата по сървъра. Полето идва от списък, не от свободен низ, а
    /// вторият ключ е ид-то: без еднозначен втори ключ две марки с едно име
    /// могат да се разменят между две страници и един ред да излезе два пъти.
    /// </summary>
    private static IQueryable<Brand> Podredi(IQueryable<Brand> marki, BrandQuery query) =>
        query.Sort switch
        {
            BrandSortFields.Name => PoKlyuch(marki, marka => marka.Name, query.Desc),
            BrandSortFields.Slug => PoKlyuch(marki, marka => marka.Slug, query.Desc),
            BrandSortFields.SortOrder => PoKlyuch(marki, marka => marka.SortOrder, query.Desc),
            BrandSortFields.Series => PoKlyuch(marki, marka => marka.Series.Count, query.Desc),
            BrandSortFields.CreatedAt => PoKlyuch(marki, marka => marka.CreatedAt, query.Desc),

            // Празно поле: ръчната подредба. Непознато поле не стига дотук —
            // валидаторът го отказва, за да не изглежда като подредено.
            _ => marki
                .OrderBy(marka => marka.SortOrder)
                .ThenBy(marka => marka.Name)
                .ThenBy(marka => marka.Id),
        };

    private static IQueryable<Brand> PoKlyuch<TKlyuch>(
        IQueryable<Brand> marki,
        Expression<Func<Brand, TKlyuch>> klyuch,
        bool obratno) =>
        (obratno ? marki.OrderByDescending(klyuch) : marki.OrderBy(klyuch))
            .ThenBy(marka => marka.Id);

    private async Task<int> SledvashtaPoziciyaAsync(CancellationToken cancellationToken)
    {
        var posleden = await _context.Brands
            .Select(marka => (int?)marka.SortOrder)
            .MaxAsync(cancellationToken);

        return (posleden ?? -1) + 1;
    }

    private Task<bool> SlugEZaetAsync(
        string slug,
        Guid? izklyuchi,
        CancellationToken cancellationToken)
    {
        var zapitvane = _context.Brands.Where(marka => marka.Slug == slug);

        if (izklyuchi is { } id)
        {
            zapitvane = zapitvane.Where(marka => marka.Id != id);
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

        return ima ? null : ("media.not_found", "Избраното лого го няма в библиотеката.");
    }

    private static BrandDetail Podroben(Brand marka, IReadOnlyList<SeriesListItem> serii) => new(
        marka.Id,
        marka.Name,
        marka.Slug,
        marka.Description,
        marka.MetaTitle,
        marka.MetaDescription,
        marka.LogoMediaAssetId,
        marka.SortOrder,
        marka.IsActive,
        marka.CreatedAt,
        marka.UpdatedAt,
        serii);

    private static string ZaetSaobshtenie(string slug) =>
        $"Адресът „{slug}“ вече е зает от друга марка.";

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();
}
