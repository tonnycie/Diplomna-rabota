using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Application.Stock;
using Pero.Domain.Catalog;

namespace Pero.Application.Catalog;

/// <summary>Всичко, което виси на оригинала и минава в копието.</summary>
public sealed record ProductCopySource(
    Guid ProductId,
    IReadOnlyList<ProductImage> Images,
    IReadOnlyList<ProductVariant> Variants,
    IReadOnlyList<ProductAttributeValue> Specs,
    IReadOnlyList<ProductCompatibility> Compatibility,
    IReadOnlyList<ProductLink> Links);

/// <summary>
/// Копирането на онова, което не е във формата за нов продукт (Р180): галерия,
/// варианти, спецификации, съвместимост, свързани продукти и началото на историята
/// на цените.
///
/// Нищо не записва само: добавя към контекста, а записът е един, този на
/// `ProductService.CreateAsync`. Така половин копие е невъзможно.
/// </summary>
public class ProductCopier
{
    private static readonly CultureInfo Bg = CultureInfo.GetCultureInfo("bg-BG");

    private readonly IPeroDbContext _context;
    private readonly StockLedger _kniga;
    private readonly IDateTime _chasovnik;
    private readonly ICurrentUser _potrebitel;

    public ProductCopier(
        IPeroDbContext context,
        StockLedger kniga,
        IDateTime chasovnik,
        ICurrentUser potrebitel)
    {
        _context = context;
        _kniga = kniga;
        _chasovnik = chasovnik;
        _potrebitel = potrebitel;
    }

    /// <summary>
    /// Чете оригинала и казва дали от него може да стане копие. `newPrice` е
    /// цената от формата; гледа се само при един вариант, защото само тогава тя
    /// замества неговата.
    /// </summary>
    public async Task<Result<ProductCopySource>> ReadAsync(
        Guid originalId,
        decimal newPrice,
        CancellationToken cancellationToken = default)
    {
        var imaGo = await _context.Products.AnyAsync(
            red => red.Id == originalId && red.Status != ProductStatus.Trashed, cancellationToken);

        if (!imaGo)
        {
            return Result<ProductCopySource>.Failure(
                "product.copy_source_not_found",
                "Оригиналът го няма или е в кошчето. Копие от него не може да се направи.");
        }

        var varianti = await _context.ProductVariants
            .AsNoTracking()
            .Include(variant => variant.Values)
            .Where(variant => variant.ProductId == originalId)
            // Изключените не се пренасят (Р211): с тях копието би имало няколко
            // варианта и цената от формата не би важала.
            .Where(VariantsInUse.VUpotreba)
            // Редът, в който ги показват панелът и магазинът.
            .OrderBy(variant => variant.SortOrder)
            .ThenBy(variant => variant.Sku)
            .ThenBy(variant => variant.Id)
            .ToListAsync(cancellationToken);

        if (varianti is [{ SalePrice: { } promociya }] && promociya >= newPrice)
        {
            return Result<ProductCopySource>.Failure(
                "product.copy_sale_price",
                $"Промоционалната цена на оригинала е {Evro(promociya)}, а новата редовна"
                + $" е {Evro(newPrice)}. Редовната трябва да е по-висока: вдигни я или"
                + " първо махни промоцията от оригинала.");
        }

        var snimki = await _context.ProductImages
            .AsNoTracking()
            .Where(snimka => snimka.ProductId == originalId)
            .ToListAsync(cancellationToken);

        var svoystva = await _context.ProductAttributeValues
            .AsNoTracking()
            .Where(svoystvo => svoystvo.ProductId == originalId)
            .ToListAsync(cancellationToken);

        var savmestimost = await _context.ProductCompatibility
            .AsNoTracking()
            .Where(vrazka => vrazka.ProductId == originalId
                || vrazka.CompatibleWithProductId == originalId)
            .ToListAsync(cancellationToken);

        var vrazki = await _context.ProductLinks
            .AsNoTracking()
            .Where(vrazka => vrazka.ProductId == originalId
                || vrazka.LinkedProductId == originalId)
            .ToListAsync(cancellationToken);

        return Result<ProductCopySource>.Success(new ProductCopySource(
            originalId, snimki, varianti, svoystva, savmestimost, vrazki));
    }

    /// <summary>
    /// Добавя копията към продукта `copyId`, който още не е записан. Номерът,
    /// цената и наличността са от формата и важат само при един вариант.
    /// </summary>
    public void Add(ProductCopySource original, Guid copyId, string? sku, decimal price, int stock)
    {
        var noviSnimki = DobaviSnimki(original.Images, copyId);

        DobaviVarianti(original.Variants, copyId, noviSnimki, sku, price, stock);
        DobaviSvoystva(original.Specs, copyId);
        DobaviSavmestimost(original, copyId);
        DobaviVrazki(original, copyId);
    }

    /// <summary>Връща старото ид на реда → новото: вариантите сочат към тези редове.</summary>
    private Dictionary<Guid, Guid> DobaviSnimki(IReadOnlyList<ProductImage> snimki, Guid copyId)
    {
        var novi = new Dictionary<Guid, Guid>();

        foreach (var snimka in snimki)
        {
            var id = Guid.CreateVersion7();

            novi[snimka.Id] = id;

            // Файлът е в общата библиотека и не се копира, само редът към него.
            _context.ProductImages.Add(new ProductImage
            {
                Id = id,
                ProductId = copyId,
                MediaAssetId = snimka.MediaAssetId,
                SortOrder = snimka.SortOrder,
                Role = snimka.Role,
                AltText = snimka.AltText,
            });
        }

        return novi;
    }

    private void DobaviVarianti(
        IReadOnlyList<ProductVariant> varianti,
        Guid copyId,
        Dictionary<Guid, Guid> noviSnimki,
        string? sku,
        decimal price,
        int stock)
    {
        var edinstven = varianti.Count == 1;

        for (var poziciya = 0; poziciya < varianti.Count; poziciya++)
        {
            var star = varianti[poziciya];
            var id = Guid.CreateVersion7();
            var cena = edinstven ? price : star.Price;

            var variant = new ProductVariant
            {
                Id = id,
                ProductId = copyId,

                // Номерът е уникален в целия магазин, затова не се копира. По
                // същата причина ги няма и баркодът и номерът от производителя,
                // а очакваната доставка е на оригинала.
                Sku = edinstven ? sku : null,
                AxisKey = star.AxisKey,
                Price = cena,
                SalePrice = star.SalePrice,
                SaleStartsAt = star.SaleStartsAt,
                SaleEndsAt = star.SaleEndsAt,

                // Без следене старото число не значи нищо (Р207).
                Stock = !star.TrackStock ? 0 : edinstven ? stock : star.Stock,
                TrackStock = star.TrackStock,
                StockStatus = star.StockStatus,
                LowStockThreshold = star.LowStockThreshold,
                ProductImageId = star.ProductImageId is { } snimka
                    && noviSnimki.TryGetValue(snimka, out var nova)
                        ? nova
                        : null,
                PackSize = star.PackSize,
                WeightGrams = star.WeightGrams,
                LengthCm = star.LengthCm,
                WidthCm = star.WidthCm,
                HeightCm = star.HeightCm,
                IsActive = star.IsActive,

                // Позицията, не старото число: при равни числа редът е по
                // номера, а копието номера няма.
                SortOrder = poziciya,
            };

            _context.ProductVariants.Add(variant);
            _kniga.DobaviNachalo(variant);

            foreach (var os in star.Values)
            {
                _context.ProductVariantValues.Add(new ProductVariantValue
                {
                    ProductVariantId = id,
                    AttributeId = os.AttributeId,
                    AttributeValueId = os.AttributeValueId,
                });
            }

            // Историята започва от днес (Р45): старите цени са на оригинала.
            _context.ProductPriceHistory.Add(
                ProductPriceHistory.Of(variant, _chasovnik.Now, _potrebitel.UserId));
        }
    }

    private void DobaviSvoystva(IReadOnlyList<ProductAttributeValue> svoystva, Guid copyId)
    {
        foreach (var svoystvo in svoystva)
        {
            _context.ProductAttributeValues.Add(new ProductAttributeValue
            {
                Id = Guid.CreateVersion7(),
                ProductId = copyId,
                AttributeId = svoystvo.AttributeId,
                AttributeValueId = svoystvo.AttributeValueId,
                RawValue = svoystvo.RawValue,
                IsHighlight = svoystvo.IsHighlight,
            });
        }
    }

    /// <summary>Двете посоки: копието застава на мястото на оригинала в двойката.</summary>
    private void DobaviSavmestimost(ProductCopySource original, Guid copyId)
    {
        foreach (var vrazka in original.Compatibility)
        {
            var pasva = vrazka.ProductId == original.ProductId;

            _context.ProductCompatibility.Add(new ProductCompatibility
            {
                ProductId = pasva ? copyId : vrazka.ProductId,
                CompatibleWithProductId = pasva ? vrazka.CompatibleWithProductId : copyId,
                SortOrder = vrazka.SortOrder,
            });
        }
    }

    /// <summary>
    /// И тук двете посоки (Р212): каквото оригиналът предлага, предлага и копието, а
    /// който предлага оригинала, предлага и него.
    /// </summary>
    private void DobaviVrazki(ProductCopySource original, Guid copyId)
    {
        foreach (var vrazka in original.Links)
        {
            var predlaga = vrazka.ProductId == original.ProductId;

            _context.ProductLinks.Add(new ProductLink
            {
                ProductId = predlaga ? copyId : vrazka.ProductId,
                LinkedProductId = predlaga ? vrazka.LinkedProductId : copyId,
                Kind = vrazka.Kind,
                SortOrder = vrazka.SortOrder,
            });
        }
    }

    private static string Evro(decimal cena) => cena.ToString("N2", Bg) + " €";
}
