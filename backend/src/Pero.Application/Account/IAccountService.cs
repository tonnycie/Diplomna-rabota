using Pero.Application.Common.Models;

namespace Pero.Application.Account;

/// <summary>
/// Профилът и адресната книга на клиента (Етап 9).
///
/// Всеки метод приема `userId` ПЪРВИ и работи само върху него. Ид-то идва от
/// токена, никога от тялото на заявката — иначе една крайна точка „редактирай
/// адрес“ редактира чужди адреси.
///
/// Отделна услуга от <see cref="Pero.Application.Users.IUserService"/>, защото
/// читателите са различни: там администратор гледа чужд запис със състояние и
/// роля, тук човек гледа своя профил. Една услуга за двете би значела или
/// админски полета в клиентски отговор, или проверка „кой пита“ във всеки
/// метод.
/// </summary>
public interface IAccountService
{
    Task<Result<AccountProfile>> ProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<Result<AccountProfile>> UpdateProfileAsync(
        Guid userId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Смяна на потребителското име — само върху себе си (решение 5):
    /// `userId` идва от токена, друг профил няма как да бъде посочен.
    /// Името не пътува в claims, затова сесиите остават.
    /// </summary>
    Task<Result<AccountProfile>> ChangeUsernameAsync(
        Guid userId,
        ChangeUsernameRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Снимката на профила (решение 15). Null маха снимката. Контролерът я
    /// пази с политика „служител“ — качване от витрината не влиза сега.
    /// </summary>
    Task<Result<AccountProfile>> SetAvatarAsync(
        Guid userId,
        ChangeAvatarRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<CustomerAddressItem>>> AddressesAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Нов адрес. ПЪРВИЯТ става по подразбиране и за доставка, и за
    /// фактуриране: клиент с един адрес, който не е по подразбиране, кара
    /// плащането да пита „кой от един?“.
    /// </summary>
    Task<Result<CustomerAddressItem>> AddAddressAsync(
        Guid userId,
        AddressInput request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Редакция. Чужд адрес връща `account.address_not_found` — 404, не 403:
    /// 403 потвърждава, че такъв запис съществува.
    /// </summary>
    Task<Result<CustomerAddressItem>> UpdateAddressAsync(
        Guid userId,
        Guid addressId,
        AddressInput request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Изтриване. Последният адрес СЕ трие: клиент има право да остане без
    /// адрес, а забрана „поне един“ би го принудила да пази адрес, на който не
    /// живее.
    ///
    /// Ако изтритият е бил по подразбиране, следващият по ред го наследява —
    /// иначе книгата остава с адреси и без избран.
    /// </summary>
    Task<Result<bool>> DeleteAddressAsync(
        Guid userId,
        Guid addressId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Кой адрес е по подразбиране. Задаването на нов СВАЛЯ стария по същата
    /// отметка — точно един за доставка и точно един за фактуриране.
    /// </summary>
    Task<Result<IReadOnlyList<CustomerAddressItem>>> SetDefaultAddressAsync(
        Guid userId,
        Guid addressId,
        SetDefaultAddressRequest request,
        CancellationToken cancellationToken = default);
}
