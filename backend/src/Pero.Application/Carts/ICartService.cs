using Pero.Application.Catalog;
using Pero.Application.Common.Models;

namespace Pero.Application.Carts;

/// <summary>
/// Количката (Етап 10).
///
/// Самоличността се подава като <see cref="CartOwner"/>, а не като `userId`:
/// количката работи и за гост, и този етап е единственият досега, в който
/// анонимен посетител има свой запис в базата. Услугата не знае нищо за
/// бисквитки и токени — контролерът ги превръща в собственик.
///
/// Всяка операция връща ЦЯЛАТА количка (Р102). Отделен лек отговор за брояча би
/// значел второ пресмятане на същите числа и два повода те да се разминат.
/// </summary>
public interface ICartService
{
    /// <summary>
    /// Количката. НЕ създава запис, ако такъв няма: иначе всеки робот, минал
    /// през `/kolichka`, оставя ред в базата. Връща празен изглед.
    /// </summary>
    Task<Result<CartView>> GetAsync(
        CartOwner owner,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// „Допълни поръчката“ (Р213). Отделно от <see cref="CartView"/>: предложенията
    /// не са част от количката и не се смятат при всяко нейно действие. И те, като
    /// четенето, не създават запис.
    /// </summary>
    Task<IReadOnlyList<CatalogCard>> SuggestionsAsync(
        CartOwner owner,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Добавя. Създава количката, ако още няма — добавянето е първото нещо,
    /// което оправдава запис.
    ///
    /// Ред със същия вариант и същото гравиране събира количествата (Р98), без
    /// да надхвърля тавана.
    /// </summary>
    Task<Result<CartView>> AddAsync(
        CartOwner owner,
        AddToCartRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Ново количество. Нула не изпразва реда — премахването е отделно
    /// действие, за да не зависи изчезването на ред от изчистено поле.
    /// </summary>
    Task<Result<CartView>> UpdateQuantityAsync(
        CartOwner owner,
        Guid itemId,
        UpdateCartItemRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<CartView>> RemoveAsync(
        CartOwner owner,
        Guid itemId,
        CancellationToken cancellationToken = default);

    Task<Result<CartView>> ClearAsync(
        CartOwner owner,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Пренася количката на госта в профилната (Р95). Вика се от
    /// <c>AuthService</c> след успешен вход, не от браузъра: отделна заявка би
    /// значела количка, която се слива само ако браузърът е сметнал за нужно
    /// да попита.
    ///
    /// Ред със същия вариант и същото гравиране събира количествата; гост
    /// количката изчезва. Безопасно е за повторно викане — при втори вход вече
    /// няма какво да се пренася.
    /// </summary>
    Task SliyAsync(
        Guid guestCartId,
        Guid userId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Чия е количката.
///
/// <paramref name="UserId"/> има предимство: влязъл човек ползва профилната си
/// количка, дори когато бисквитката още носи стар ключ от преди входа.
/// <paramref name="GuestCartId"/> е ключът от бисквитката.
///
/// И двете празни значи посетител без количка — законно състояние, не грешка.
/// </summary>
public readonly record struct CartOwner(Guid? UserId, Guid? GuestCartId)
{
    public static CartOwner Klient(Guid userId) => new(userId, null);

    public static CartOwner Gost(Guid? guestCartId) => new(null, guestCartId);
}
