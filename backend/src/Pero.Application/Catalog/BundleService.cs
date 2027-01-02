using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Catalog;

namespace Pero.Application.Catalog;

/// <summary>
/// Мениджърът на бъндълите „Често купувани заедно“ (Р218, Р219): списъкът с
/// броячите, `all` за попъпа, подробното четене и целият запис.
///
/// Закачанията към продукт НЕ са тук — те са списък НА ПРОДУКТА и живеят в
/// `ProductContentService` при другите му списъци (Р220).
/// </summary>
public interface IBundleService
{
    Task<BundleListResult> ListAsync(BundleQuery query, CancellationToken cancellationToken = default);

    /// <summary>Всички бъндъли като подробни записи, по заглавие — за попъпа „Добави бъндъли“ (И8).</summary>
    Task<IReadOnlyList<BundleDetail>> AllAsync(CancellationToken cancellationToken = default);

    Task<Result<BundleDetail>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<BundleDetail>> CreateAsync(
        BundleInput request,
        CancellationToken cancellationToken = default);

    Task<Result<BundleDetail>> UpdateAsync(
        Guid id,
        BundleInput request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public class BundleService : IBundleService
{
    private readonly IPeroDbContext _context;
    private readonly BundleReader _chetec;

    public BundleService(IPeroDbContext context, BundleReader chetec)
    {
        _context = context;
        _chetec = chetec;
    }

    public async Task<BundleListResult> ListAsync(
        BundleQuery query,
        CancellationToken cancellationToken = default)
    {
        var bandali = _context.Bundles.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var tarsene = $"%{query.Search.Trim()}%";

            // Like, не Contains, както при марките: колацията на базата не
            // различава регистъра и за кирилица.
            bandali = bandali.Where(bandal => EF.Functions.Like(bandal.Title, tarsene));
        }

        // Броячите са върху ЦЯЛОТО, като при „Продукти“: лентата на
        // състоянията показва магазина, не търсенето, и филтърът по
        // състояние не я променя.
        var poSastoyanie = await _context.Bundles
            .AsNoTracking()
            .GroupBy(bandal => bandal.Status)
            .Select(grupa => new { Sastoyanie = grupa.Key, Broy = grupa.Count() })
            .ToListAsync(cancellationToken);

        var counts = new BundleCounts(
            poSastoyanie.Sum(red => red.Broy),
            poSastoyanie.Where(red => red.Sastoyanie == BundleStatus.Published).Sum(red => red.Broy),
            poSastoyanie.Where(red => red.Sastoyanie == BundleStatus.Draft).Sum(red => red.Broy));

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            bandali = bandali.Where(bandal => bandal.Status == query.Status);
        }

        var obshto = await bandali.CountAsync(cancellationToken);

        // Подразбирането е на полето: датата низходящо (най-новият отгоре),
        // заглавието възходящо — както човек чете списък с имена.
        var pole = string.IsNullOrWhiteSpace(query.Sort) ? BundleSortFields.Date : query.Sort;
        var nizhodyashto = query.Desc ?? (pole == BundleSortFields.Date);

        bandali = (pole, nizhodyashto) switch
        {
            (BundleSortFields.Title, false) => bandali
                .OrderBy(bandal => bandal.Title).ThenBy(bandal => bandal.Id),
            (BundleSortFields.Title, true) => bandali
                .OrderByDescending(bandal => bandal.Title).ThenBy(bandal => bandal.Id),
            (_, false) => bandali
                .OrderBy(bandal => bandal.CreatedAt).ThenBy(bandal => bandal.Id),
            _ => bandali
                .OrderByDescending(bandal => bandal.CreatedAt).ThenBy(bandal => bandal.Id),
        };

        var stranica = await bandali
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(bandal => new
            {
                bandal.Id,
                bandal.Title,
                bandal.Status,
                bandal.CreatedAt,
                bandal.PrimaryDiscountPercent,
            })
            .ToListAsync(cancellationToken);

        var idta = stranica.Select(bandal => bandal.Id).ToList();

        // Двете списъчни колони — с по една заявка за цялата страница, не по
        // една на ред (същата поука като при броячите на купоните).
        var sastav = await _context.BundleItems
            .AsNoTracking()
            .Where(red => idta.Contains(red.BundleId))
            .Select(red => new
            {
                red.BundleId,
                red.ProductId,
                Name = red.Product!.Name,
                red.SortOrder,
            })
            .ToListAsync(cancellationToken);

        var zakachaniya = await _context.ProductBundles
            .AsNoTracking()
            .Where(red => idta.Contains(red.BundleId))
            .Select(red => new
            {
                red.BundleId,
                red.ProductId,
                Name = red.Product!.Name,
            })
            .ToListAsync(cancellationToken);

        var items = stranica
            .Select(bandal => new BundleListItem(
                bandal.Id,
                bandal.Title,
                bandal.Status,
                bandal.CreatedAt,
                bandal.PrimaryDiscountPercent,
                zakachaniya
                    .Where(red => red.BundleId == bandal.Id)
                    // По име: „кои продукти го показват“ е списък за четене,
                    // а редът на закачане е ред в ЧУЖДИЯ таб.
                    .OrderBy(red => red.Name)
                    .Select(red => new BundleProductRef(red.ProductId, red.Name))
                    .ToList(),
                sastav
                    .Where(red => red.BundleId == bandal.Id)
                    .OrderBy(red => red.SortOrder)
                    .Select(red => new BundleProductRef(red.ProductId, red.Name))
                    .ToList()))
            .ToList();

        return new BundleListResult(items, obshto, counts);
    }

    public async Task<IReadOnlyList<BundleDetail>> AllAsync(
        CancellationToken cancellationToken = default)
    {
        // Наведнъж, без страници (И8): бъндълите са десетки, не хиляди, а
        // попъпът ги рисува целите, със съставите — страница по страница би
        // значело търсачка, каквато собственикът изрично не поиска.
        var idta = await _context.Bundles
            .AsNoTracking()
            .Select(bandal => bandal.Id)
            .ToListAsync(cancellationToken);

        return (await _chetec.DetailiAsync(idta, cancellationToken))
            .OrderBy(bandal => bandal.Title, StringComparer.CurrentCulture)
            .ThenBy(bandal => bandal.Id)
            .ToList();
    }

    public async Task<Result<BundleDetail>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var detail = (await _chetec.DetailiAsync([id], cancellationToken)).FirstOrDefault();

        return detail is null
            ? Result<BundleDetail>.Failure("bundle.not_found", "Няма такъв бъндъл.")
            : Result<BundleDetail>.Success(detail);
    }

    public async Task<Result<BundleDetail>> CreateAsync(
        BundleInput request,
        CancellationToken cancellationToken = default)
    {
        if (await OtkazAsync(request, cancellationToken) is { } otkaz)
        {
            return otkaz;
        }

        var bandal = new Bundle
        {
            Id = Guid.CreateVersion7(),
            Title = request.Title.Trim(),
            Status = request.Status,
            PrimaryDiscountPercent = request.PrimaryDiscountPercent,
            AllowCustomize = request.AllowCustomize,
            DefaultChecked = request.DefaultChecked,
            HideOutOfStock = request.HideOutOfStock,
        };

        for (var poziciya = 0; poziciya < request.Items.Count; poziciya++)
        {
            bandal.Items.Add(new BundleItem
            {
                BundleId = bandal.Id,
                ProductId = request.Items[poziciya].ProductId,
                DiscountPercent = request.Items[poziciya].DiscountPercent,
                SortOrder = poziciya,
            });
        }

        _context.Bundles.Add(bandal);
        await _context.SaveChangesAsync(cancellationToken);

        return await GetAsync(bandal.Id, cancellationToken);
    }

    public async Task<Result<BundleDetail>> UpdateAsync(
        Guid id,
        BundleInput request,
        CancellationToken cancellationToken = default)
    {
        var bandal = await _context.Bundles
            .Include(red => red.Items)
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (bandal is null)
        {
            return Result<BundleDetail>.Failure("bundle.not_found", "Няма такъв бъндъл.");
        }

        if (await OtkazAsync(request, cancellationToken) is { } otkaz)
        {
            return otkaz;
        }

        // Другата посока на правилото от `SetBundlesAsync` (Р219): в състава
        // не влиза продукт, към чиято страница този бъндъл вече е закачен.
        var poiskani = request.Items.Select(red => red.ProductId).ToList();

        var zakachen = await _context.ProductBundles
            .AnyAsync(
                red => red.BundleId == id && poiskani.Contains(red.ProductId),
                cancellationToken);

        if (zakachen)
        {
            return Result<BundleDetail>.Failure(
                "bundle.contains_product",
                "Бъндълът не може да съдържа продукт, към който е закачен.");
        }

        bandal.Title = request.Title.Trim();
        bandal.Status = request.Status;
        bandal.PrimaryDiscountPercent = request.PrimaryDiscountPercent;
        bandal.AllowCustomize = request.AllowCustomize;
        bandal.DefaultChecked = request.DefaultChecked;
        bandal.HideOutOfStock = request.HideOutOfStock;

        // Разликов запис, като `Zameni`, но С НАМАЛЕНИЕ на реда: наличният
        // ред се обновява НА МЯСТО, та повторният идентичен запис да не
        // пипне нищо в базата (И10) — изтрий-и-създай би писал при всеки
        // натиснат „Запази“.
        var ostavat = poiskani.ToHashSet();

        foreach (var red in bandal.Items.Where(red => !ostavat.Contains(red.ProductId)).ToList())
        {
            _context.BundleItems.Remove(red);
            bandal.Items.Remove(red);
        }

        for (var poziciya = 0; poziciya < request.Items.Count; poziciya++)
        {
            var iskan = request.Items[poziciya];
            var nalichen = bandal.Items.Find(red => red.ProductId == iskan.ProductId);

            if (nalichen is not null)
            {
                nalichen.DiscountPercent = iskan.DiscountPercent;
                nalichen.SortOrder = poziciya;

                continue;
            }

            bandal.Items.Add(new BundleItem
            {
                BundleId = bandal.Id,
                ProductId = iskan.ProductId,
                DiscountPercent = iskan.DiscountPercent,
                SortOrder = poziciya,
            });
        }

        await _context.SaveChangesAsync(cancellationToken);

        return await GetAsync(bandal.Id, cancellationToken);
    }

    public async Task<Result<bool>> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var bandal = await _context.Bundles
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (bandal is null)
        {
            return Result<bool>.Failure("bundle.not_found", "Няма такъв бъндъл.");
        }

        // Окончателно, без кошче (Р218); съставът и закачанията ги чисти
        // каскадата — двете таблици имат по един път и тя минава.
        _context.Bundles.Remove(bandal);
        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    // --- Помощници --------------------------------------------------------

    /// <summary>
    /// Проверките на самия запис. Валидаторът ги прави преди контролера, а
    /// тук са повторени като при купоните (`CouponRules.Validen` в услугата):
    /// услуга, вярна само когато я вика точно този контролер, не е вярна.
    /// </summary>
    private async Task<Result<BundleDetail>?> OtkazAsync(
        BundleInput request,
        CancellationToken cancellationToken)
    {
        var zaglavie = (request.Title ?? string.Empty).Trim();

        if (zaglavie.Length is 0 or > 200)
        {
            return Result<BundleDetail>.Failure(
                "bundle.invalid", "Напиши заглавие до 200 знака.");
        }

        if (!BundleStatus.Vsichki.Contains(request.Status, StringComparer.Ordinal))
        {
            return Result<BundleDetail>.Failure(
                "bundle.invalid", "Състоянието е чернова или публикуван.");
        }

        if (!BundleRules.ValidenProcent(request.PrimaryDiscountPercent)
            || request.Items.Any(red => !BundleRules.ValidenProcent(red.DiscountPercent)))
        {
            return Result<BundleDetail>.Failure(
                "bundle.invalid", "Намалението е цяло число, процент от 0 до 100.");
        }

        if (request.Items.Select(red => red.ProductId).Distinct().Count() != request.Items.Count)
        {
            return Result<BundleDetail>.Failure(
                "bundle.invalid", "Един и същ продукт е посочен два пъти.");
        }

        if (!BundleRules.VPredelaNaSastava(request.Items.Count))
        {
            return Result<BundleDetail>.Failure(
                "bundle.invalid", $"До {CatalogLimits.ProduktiVBandal} продукта в бъндъл.");
        }

        if (request.Status == BundleStatus.Published
            && !BundleRules.MozheDaBadePublikuvan(request.Items.Count))
        {
            return Result<BundleDetail>.Failure(
                "bundle.empty", "Публикуваният бъндъл трябва да има поне един продукт.");
        }

        var idta = request.Items.Select(red => red.ProductId).Distinct().ToList();

        if (idta.Count > 0)
        {
            var namereni = await _context.Products
                .CountAsync(red => idta.Contains(red.Id), cancellationToken);

            if (namereni != idta.Count)
            {
                return Result<BundleDetail>.Failure(
                    "bundle.items_invalid", "Един от посочените продукти го няма.");
            }
        }

        return null;
    }
}
