using Pero.Application.Common.Models;

namespace Pero.Application.Catalog;

public interface IProductService
{
    Task<PagedResult<ProductListItem>> SearchAsync(
        ProductQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Колко са всички без кошчето и колко са във всяко състояние (Р173).</summary>
    Task<ProductCounts> CountsAsync(CancellationToken cancellationToken = default);

    Task<Result<ProductDetail>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<ProductDetail>> CreateAsync(
        ProductCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ProductDetail>> UpdateAsync(
        Guid id,
        ProductUpdateRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Трие окончателно, само от кошчето (Р178). Продукт, който е поръчван или
    /// има движение в склада, не се трие, а става „изчерпан“: резултатът казва
    /// кое от двете е станало.
    /// </summary>
    Task<Result<ProductDeleteResult>> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Мести в кошчето (Р173). Всички или нито един: записът е един. Няма
    /// отказ — непознатите и вече преместените се броят като прескочени.
    /// </summary>
    Task<ProductTrashResult> TrashAsync(
        ProductTrashRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Връща от кошчето, винаги като чернова: предишното състояние не се
    /// помни, а в магазина се стига само през проверката за пълнота (Р42).
    /// </summary>
    Task<Result<ProductDetail>> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Опитва да публикува. Дали продуктът е публикуван, е в резултата, защото
    /// липсващи полета не са повреда в заявката. Отказва само когато продуктът
    /// го няма или е в кошчето (Р173).
    /// </summary>
    Task<Result<ProductPublishOutcome>> PublishAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Сваля от продажба. Състоянието става „скрит“, не „чернова“: адресът е
    /// бил в индекса и Етап 8 ще връща 410 за него, не 404. Отказва за продукт
    /// в кошчето (Р173).
    /// </summary>
    Task<Result<ProductDetail>> UnpublishAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
