namespace Pero.Application.Common.Models;

/// <summary>
/// Страница от списък. Общ за всички таблици в панела, за да не измисля всеки
/// екран свой формат — `DataTablePage` чака точно тези четири неща.
/// </summary>
public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total)
{
    public int Pages => PageSize <= 0 ? 1 : (int)Math.Ceiling((double)Total / PageSize);
}
