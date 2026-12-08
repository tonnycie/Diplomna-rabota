using Pero.Application.Common.Models;

namespace Pero.Application.Catalog;

public interface IAttributeService
{
    Task<PagedResult<AttributeListItem>> SearchAsync(
        AttributeQuery query,
        CancellationToken cancellationToken = default);

    Task<Result<AttributeDetail>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<AttributeDetail>> CreateAsync(
        AttributeCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<AttributeDetail>> UpdateAsync(
        Guid id,
        AttributeUpdateRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Изтрива атрибута ЗАЕДНО със стойностите му (чуждият ключ е каскада).
    /// Връща колко стойности са отишли с него, за да го каже панелът.
    /// От Етап 5 ще се отказва с 409, когато продукт го носи.
    /// </summary>
    Task<Result<int>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<AttributeValueItem>>> ListValuesAsync(
        Guid attributeId,
        CancellationToken cancellationToken = default);

    Task<Result<AttributeValueItem>> CreateValueAsync(
        Guid attributeId,
        AttributeValueCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<AttributeValueItem>> UpdateValueAsync(
        Guid valueId,
        AttributeValueUpdateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> ReorderValuesAsync(
        Guid attributeId,
        AttributeValueReorderRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> DeleteValueAsync(Guid valueId, CancellationToken cancellationToken = default);
}
