using Pero.Application.Common.Models;

namespace Pero.Application.Catalog;

public interface ICategoryService
{
    /// <summary>
    /// Цялото дърво, включително скритите категории: това е изгледът на
    /// панела. Витрината получава своя филтриран изглед в Етап 3.7.
    /// </summary>
    Task<IReadOnlyList<CategoryNode>> GetTreeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Дървото за менюто на витрината: само `IsActive && ShowInMenu`, и само
    /// онова, до което има път през менюто — скрит родител скрива поддървото
    /// си, инак дете без път би изскочило като корен.
    /// </summary>
    Task<IReadOnlyList<CategoryNode>> GetMenuTreeAsync(CancellationToken cancellationToken = default);

    Task<Result<CategoryDetail>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<CategoryDetail>> CreateAsync(
        CategoryCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<CategoryDetail>> UpdateAsync(
        Guid id,
        CategoryUpdateRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Нов родител и нов номер между братята. Обновява пътищата и
    /// дълбочините на цялото поддърво.
    /// </summary>
    Task<Result<CategoryDetail>> MoveAsync(
        Guid id,
        CategoryMoveRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> ReorderAsync(
        CategoryReorderRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
