using Pero.Application.Common.Models;

namespace Pero.Application.Customers;

/// <summary>
/// Клиентите в панела (Ф2.4, Етап 14).
///
/// Отделен от `IUserService`, който пази СЛУЖИТЕЛИТЕ. Двата списъка гледат
/// една таблица, но са различни екрани с различни права и различни забрани:
/// служителят се кани и му се сменя ролята, клиентът се регистрира сам и роля
/// не получава. Една услуга за двете значи метод `CreateAsync`, който трябва
/// да знае кой го вика — а това е два метода, слети в един.
/// </summary>
public interface ICustomerService
{
    Task<PagedResult<CustomerRow>> ListAsync(
        CustomerFilters filtri,
        CancellationToken cancellationToken = default);

    Task<Result<CustomerDetail>> DetailAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Включване и изключване (Р169). Изтриване няма: изключеният не влиза,
    /// но поръчките му остават — те са документи, не негова собственост.
    /// </summary>
    Task<Result<bool>> SetActiveAsync(
        Guid id,
        bool active,
        CancellationToken cancellationToken = default);
}
