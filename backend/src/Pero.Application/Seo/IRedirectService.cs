using Pero.Application.Common.Models;

namespace Pero.Application.Seo;

/// <summary>
/// Списъкът с пренасочвания и ръчното добавяне (решение Р55).
///
/// Логиката е от Етап 3 и остава в `IRedirectWriter`: маха обратното, свива
/// веригата, записва. Тук се добавя онова, което само ръчният вход иска —
/// отказ вместо тихо презаписване и проверка за цикъл.
/// </summary>
public interface IRedirectService
{
    Task<PagedResult<RedirectItem>> GetAsync(
        RedirectQuery query,
        CancellationToken cancellationToken = default);

    Task<Result<RedirectItem>> CreateAsync(
        RedirectCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
