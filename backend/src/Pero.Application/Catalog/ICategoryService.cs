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

    /// <summary>
    /// Табличният изглед: редове в реда на дървото (с дълбочина за отстъпа),
    /// с брой продукти включително подкатегориите. Търсенето дава плосък
    /// резултат; подредбата по колона също.
    /// </summary>
    Task<PagedResult<CategoryTableRow>> GetTableAsync(
        CategoryTableQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Масово действие върху списък ид-та. Частичният успех е очакван изход:
    /// отчетът казва колко минаха и кой ред защо е пропуснат.
    /// </summary>
    Task<CategoryBulkResult> BulkAsync(
        CategoryBulkRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Филтрите на категорията, подредени. Когато категорията няма свои,
    /// връща тези на най-близкия предшественик, който има — вижте
    /// <see cref="CategoryAttributesResult"/>.
    /// </summary>
    Task<Result<CategoryAttributesResult>> GetAttributesAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Цялата връзка наведнъж: списъкът заменя предишния и редът му става
    /// редът на филтрите. Записва се върху самата категория, дори когато
    /// дотогава е наследявала.
    /// </summary>
    Task<Result<CategoryAttributesResult>> SetAttributesAsync(
        Guid id,
        CategoryAttributesRequest request,
        CancellationToken cancellationToken = default);
}
