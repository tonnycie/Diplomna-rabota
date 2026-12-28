using Pero.Application.Common.Models;

namespace Pero.Application.Catalog;

/// <summary>
/// Галерията, спецификациите, съвместимостта и свързаните продукти: списъците,
/// които висят на продукта и се записват НАВЕДНЪЖ (Етап 5.5, Р212).
///
/// Отделна услуга от `ProductService` нарочно. Списъците нямат нищо общо
/// със състоянието на продукта и с правилото за публикуване — те само пълнят
/// неговите табове. Докато бяха в едната услуга, тя трябваше да знае за
/// медийната библиотека, за речниците на атрибутите и за другите продукти,
/// тоест за почти целия каталог.
/// </summary>
public interface IProductContentService
{
    Task<Result<IReadOnlyList<ProductImageItem>>> ImagesAsync(
        Guid productId,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<ProductImageItem>>> SetImagesAsync(
        Guid productId,
        ProductImagesRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Кадрите за 360° изглед, по реда на въртене.</summary>
    Task<Result<IReadOnlyList<ProductSpinImageItem>>> SpinImagesAsync(
        Guid productId,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<ProductSpinImageItem>>> SetSpinImagesAsync(
        Guid productId,
        ProductSpinImagesRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ProductSpecsResult>> SpecsAsync(
        Guid productId,
        CancellationToken cancellationToken = default);

    Task<Result<ProductSpecsResult>> SetSpecsAsync(
        Guid productId,
        ProductSpecsRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ProductCompatibilityResult>> CompatibilityAsync(
        Guid productId,
        CancellationToken cancellationToken = default);

    Task<Result<ProductCompatibilityResult>> SetCompatibilityAsync(
        Guid productId,
        ProductCompatibilityRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ProductLinksResult>> LinksAsync(
        Guid productId,
        CancellationToken cancellationToken = default);

    Task<Result<ProductLinksResult>> SetLinksAsync(
        Guid productId,
        ProductLinksRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Закачените бъндъли, по реда на закачане (Р218, Р220).</summary>
    Task<Result<IReadOnlyList<BundleDetail>>> BundlesAsync(
        Guid productId,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<BundleDetail>>> SetBundlesAsync(
        Guid productId,
        ProductBundlesRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Членовете на групата вариации, по общия ред (Р221, Р222).</summary>
    Task<Result<ProductVariationsResult>> VariationsAsync(
        Guid productId,
        CancellationToken cancellationToken = default);

    Task<Result<ProductVariationsResult>> SetVariationsAsync(
        Guid productId,
        ProductVariationsRequest request,
        CancellationToken cancellationToken = default);
}
