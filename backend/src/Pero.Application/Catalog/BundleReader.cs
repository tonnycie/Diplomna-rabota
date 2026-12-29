using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;

namespace Pero.Application.Catalog;

/// <summary>
/// Строи подробния запис на бъндъл (Р218) — настройките плюс състава със
/// снимка, редовна цена и намаление на всеки ред.
///
/// Едно място, без интерфейс (както `CatalogCards`): записът се чете в
/// четири различни отговора — подробното четене, `all` за попъпа, табът на
/// продукта и отговорът на запис — и строен на две места би се разминал при
/// първото ново поле.
/// </summary>
public class BundleReader
{
    private readonly IPeroDbContext _context;

    public BundleReader(IPeroDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Подробните записи на дадените бъндъли, без определен ред: кой ред е
    /// пръв решава викащият — списъкът по заглавие, табът по закачането.
    /// </summary>
    public async Task<List<BundleDetail>> DetailiAsync(
        IReadOnlyCollection<Guid> idta,
        CancellationToken cancellationToken)
    {
        if (idta.Count == 0)
        {
            return [];
        }

        var bandali = await _context.Bundles
            .AsNoTracking()
            .Where(bandal => idta.Contains(bandal.Id))
            .Select(bandal => new
            {
                bandal.Id,
                bandal.Title,
                bandal.Status,
                bandal.PrimaryDiscountPercent,
                bandal.AllowCustomize,
                bandal.DefaultChecked,
                bandal.HideOutOfStock,
                bandal.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        var redove = await _context.BundleItems
            .AsNoTracking()
            .Where(red => idta.Contains(red.BundleId))
            .Select(red => new { red.BundleId, red.ProductId, red.DiscountPercent, red.SortOrder })
            .ToListAsync(cancellationToken);

        // Името, снимката и цената — по същия път като при съвместимостта.
        var danni = await ProductCardData.ZaProduktiAsync(
            _context,
            redove.Select(red => red.ProductId).Distinct().ToList(),
            cancellationToken);

        return bandali
            .Select(bandal => new BundleDetail(
                bandal.Id,
                bandal.Title,
                bandal.Status,
                bandal.PrimaryDiscountPercent,
                bandal.AllowCustomize,
                bandal.DefaultChecked,
                bandal.HideOutOfStock,
                bandal.CreatedAt,
                redove
                    .Where(red => red.BundleId == bandal.Id)
                    .OrderBy(red => red.SortOrder)
                    .Select(red =>
                    {
                        // Чуждият ключ пази реда да сочи към истински продукт,
                        // затова липсата тук е невъзможна; проверката е само да
                        // не гръмне четене върху база, пипана на ръка.
                        var produkt = danni.GetValueOrDefault(red.ProductId);

                        return produkt is null
                            ? null
                            : new BundleItemDetail(
                                red.ProductId,
                                produkt.Name,
                                produkt.Status,
                                produkt.ThumbUrl,
                                produkt.MinPrice,
                                red.DiscountPercent,
                                red.SortOrder);
                    })
                    .Where(red => red is not null)
                    .Select(red => red!)
                    .ToList()))
            .ToList();
    }
}
