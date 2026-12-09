using Pero.Application.Common.Models;

namespace Pero.Application.Catalog;

/// <summary>
/// Вариантите са в своя услуга, не в `ProductService`.
///
/// Причината е различна от онази при стойностите на атрибут в Етап 4: там
/// всяко действие минаваше през едно и също питане за АТРИБУТА, затова двете
/// стояха заедно. Тук всяко действие минава през питания за ВАРИАНТА — ос ли е
/// този атрибут, заето ли е съчетанието, зает ли е номерът — и те не засягат
/// продукта. А `ProductService` вече е на седемстотин реда.
/// </summary>
public interface IProductVariantService
{
    Task<Result<IReadOnlyList<ProductVariantItem>>> ListAsync(
        Guid productId,
        CancellationToken cancellationToken = default);

    Task<Result<ProductVariantItem>> CreateAsync(
        Guid productId,
        VariantCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ProductVariantItem>> UpdateAsync(
        Guid variantId,
        VariantUpdateRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Отказва последния вариант: продукт без вариант не се купува.</summary>
    Task<Result<bool>> DeleteAsync(Guid variantId, CancellationToken cancellationToken = default);

    Task<Result<VariantGenerateResult>> GenerateAsync(
        Guid productId,
        VariantGenerateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> ReorderAsync(
        Guid productId,
        VariantReorderRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Историята на цените, най-новото първо. Чете се от екрана; правилото
    /// „най-ниската от последните 30 дни“ се прилага в Етап 8.
    /// </summary>
    Task<Result<IReadOnlyList<VariantPriceHistoryItem>>> PriceHistoryAsync(
        Guid variantId,
        CancellationToken cancellationToken = default);
}
