using Pero.Application.Common.Models;

namespace Pero.Application.Catalog;

public interface IProductService
{
    Task<PagedResult<ProductListItem>> SearchAsync(
        ProductQuery query,
        CancellationToken cancellationToken = default);

    Task<Result<ProductDetail>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<ProductDetail>> CreateAsync(
        ProductCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ProductDetail>> UpdateAsync(
        Guid id,
        ProductUpdateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Опитва да публикува. Опитът винаги успява — дали продуктът е
    /// публикуван, е в резултата, защото липсващи полета не са повреда в
    /// заявката. Отказва само когато продуктът го няма.
    /// </summary>
    Task<Result<ProductPublishOutcome>> PublishAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Сваля от продажба. Състоянието става „скрит“, не „чернова“: адресът е
    /// бил в индекса и Етап 8 ще връща 410 за него, не 404.
    /// </summary>
    Task<Result<ProductDetail>> UnpublishAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
