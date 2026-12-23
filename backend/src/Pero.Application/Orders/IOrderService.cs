using Pero.Application.Carts;
using Pero.Application.Common.Models;

namespace Pero.Application.Orders;

/// <summary>
/// Създаването и четенето на поръчки.
///
/// Отделна услуга от `CheckoutOptionsService` (Етап 11) по същата причина, по
/// която `UserService` е отделна от `AccountService`: онази ЧЕТЕ какво може да
/// се избере, тази ПРИЕМА избора и превръща количката в документ.
/// </summary>
public interface IOrderService
{
    /// <summary>
    /// Създава поръчка от текущата количка.
    ///
    /// Всичко — свалянето на наличността, изпразването на количката, записът
    /// на употребата на купона и писмото — минава в ЕДНА транзакция. Писмо,
    /// пратено извън нея, тръгва и при провалена поръчка.
    /// </summary>
    Task<Result<OrderCreated>> CreateAsync(
        CartOwner owner,
        CreateOrderRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Поръчка по номер.
    ///
    /// Гостът подава токен (Р141); влезлият клиент — не, защото профилът му е
    /// доказателството. Чужда поръчка връща **404**, не 403: „няма такава“ не
    /// казва на налучкващия, че е познал номера.
    /// </summary>
    Task<Result<OrderView>> GetAsync(
        string nomer,
        string? token,
        Guid? userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Фактурата като ГОТОВА HTML страница (Етап 13).
    ///
    /// Връща HTML, а не данни за рендиране: документът е един и същ за всички
    /// изходи — екран, принтер, PDF от браузъра — и сглобяването му на две
    /// места значи две фактури, които се разминават.
    ///
    /// Достъпът е същият като на `GetAsync`. Отказана и върната поръчка нямат
    /// фактура (Р149) и получават `order.invoice_not_due`.
    /// </summary>
    Task<Result<string>> InvoiceAsync(
        string nomer,
        string? token,
        Guid? userId,
        CancellationToken cancellationToken = default);

    /// <summary>Поръчките на влезлия клиент — „Моите поръчки“ (Р90).</summary>
    Task<Result<IReadOnlyList<OrderSummary>>> MineAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Какво прави купонът с текущата количка. **Нищо не се записва** —
    /// употребата се пише чак при създаването на поръчката.
    /// </summary>
    Task<Result<CouponPreview>> PreviewCouponAsync(
        CartOwner owner,
        ApplyCouponRequest request,
        string? imeyl,
        CancellationToken cancellationToken = default);
}
