using Pero.Application.Carts;
using Pero.Application.Common.Models;

namespace Pero.Application.Checkout;

/// <summary>
/// Методите на доставка и плащане за ТЕКУЩАТА количка (Етап 11).
///
/// Отделна услуга от `CartService`, защото читателят е друг: количката казва
/// какво е избрано, тази услуга казва какво може да се избере. Слети в една,
/// те биха значели четене на методите при всяко добавяне на продукт.
///
/// Услугата НЕ пази избор (Р121): той се прави в checkout-а и влиза в
/// поръчката. Поле в количката би значело състояние, което изтича заедно с
/// цените.
/// </summary>
public interface ICheckoutOptionsService
{
    Task<Result<CheckoutOptions>> OptionsAsync(
        CartOwner owner,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Офисите по град (Р116). Търсене, не падащ списък: падащ списък с 400
    /// офиса е списък, в който никой не намира своя.
    /// </summary>
    Task<Result<IReadOnlyList<OfficeView>>> OfficesAsync(
        OfficeQuery request,
        CancellationToken cancellationToken = default);
}
