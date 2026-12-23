using Pero.Application.Common.Models;

namespace Pero.Application.Orders;

/// <summary>
/// Обработката на поръчката от панела (Етап 13).
///
/// Отделен интерфейс от `IOrderService`, който прави поръчки: онзи живее на
/// витрината и не бива да има метод „смени състоянието“ — една услуга с
/// двата свята в себе си рано или късно получава крайна точка, която е
/// забравила кой я вика.
/// </summary>
public interface IOrderAdminService
{
    Task<OrderAdminPage> ListAsync(
        OrderAdminFilters filtri,
        CancellationToken cancellationToken = default);

    Task<Result<OrderAdminDetail>> DetailAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<Result<OrderAdminDetail>> ChangeStatusAsync(
        Guid id,
        ChangeOrderStatusRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<OrderAdminDetail>> ChangePaymentStateAsync(
        Guid id,
        ChangePaymentStateRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<OrderAdminDetail>> SetTrackingAsync(
        Guid id,
        SetTrackingRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<OrderAdminDetail>> AddNoteAsync(
        Guid id,
        AddOrderNoteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Отмяна по искане на КЛИЕНТА, от витрината.
    ///
    /// Отделен метод, а не `ChangeStatusAsync` с флаг: прозорецът е друг
    /// (Р147), правото е друго (своята поръчка, не всички) и съобщението при
    /// отказ е друго. Флаг, който сменя и трите, е три метода в един.
    /// </summary>
    Task<Result<bool>> CancelByCustomerAsync(
        string nomer,
        Guid userId,
        CancellationToken cancellationToken = default);
}
