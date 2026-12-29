using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Catalog;
using Pero.Domain.Media;

namespace Pero.Application.Catalog;

/// <summary>
/// Данните на продукт за ред в списък на панела: име, състояние, марка,
/// миниатюра и редовна цена. Общи за съвместимостта, свързаните продукти
/// (Р212) и бъндълите (Р218) — една заявка и една представа коя е „снимката“
/// и какво е „цената“; написано два пъти, второто копие би изостанало при
/// първата промяна (точно затова е изнесено от `ProductContentService`).
/// </summary>
internal static class ProductCardData
{
    internal static async Task<Dictionary<Guid, CompatibleProductItem>> ZaProduktiAsync(
        IPeroDbContext context,
        List<Guid> idta,
        CancellationToken cancellationToken)
    {
        if (idta.Count == 0)
        {
            return [];
        }

        var redove = await context.Products
            .AsNoTracking()
            .Where(produkt => idta.Contains(produkt.Id))
            .Select(produkt => new
            {
                produkt.Id,
                produkt.Name,
                produkt.Slug,
                produkt.Kind,
                produkt.Status,
                BrandName = produkt.Brand == null ? null : produkt.Brand.Name,
                MainImage = produkt.Images
                    .OrderByDescending(snimka => snimka.Role == ProductImageRole.Main)
                    .ThenBy(snimka => snimka.SortOrder)
                    .Select(snimka => (Guid?)snimka.MediaAssetId)
                    .FirstOrDefault(),
                MinPrice = produkt.Variants
                    .Where(variant => variant.IsActive)
                    .Min(variant => (decimal?)variant.Price),
            })
            .ToListAsync(cancellationToken);

        return redove.ToDictionary(
            produkt => produkt.Id,
            produkt => new CompatibleProductItem(
                produkt.Id,
                produkt.Name,
                produkt.Slug,
                produkt.Kind.ToString(),
                produkt.Status.ToString(),
                produkt.BrandName,
                produkt.MainImage,
                produkt.MainImage is { } snimka
                    ? MediaUrls.Za(snimka, MediaVariants.Thumb)
                    : null,
                produkt.MinPrice,
                0));
    }
}
