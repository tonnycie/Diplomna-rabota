using Pero.Application.Common.Models;

namespace Pero.Application.Catalog;

public interface IAttributeGroupService
{
    /// <summary>
    /// Всички групи, подредени. Без страници: групите са единици — „Писане“,
    /// „Материал и изработка“, „Размери“.
    /// </summary>
    Task<IReadOnlyList<AttributeGroupItem>> ListAsync(CancellationToken cancellationToken = default);

    Task<Result<AttributeGroupItem>> CreateAsync(
        AttributeGroupCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<AttributeGroupItem>> UpdateAsync(
        Guid id,
        AttributeGroupUpdateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> ReorderAsync(
        AttributeGroupReorderRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Изтриването НЕ се отказва при атрибути в групата: те остават без
    /// група, което е законно състояние („не се показва в спецификациите“).
    /// Връща колко атрибута са останали без група, за да го каже панелът.
    /// </summary>
    Task<Result<int>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
