using Pero.Application.Common.Models;

namespace Pero.Application.Auth;

public interface IAuthService
{
    /// <summary>
    /// Вход. <paramref name="guestCartId"/> е ключът от бисквитката на
    /// количката, ако браузърът носи такава: след успешен вход количката на
    /// госта се пренася в профилната (Етап 10, Р95).
    ///
    /// Пренасянето е ТУК, а не отделна заявка от браузъра, защото количка,
    /// която се слива само ако браузърът е сметнал за нужно да попита, се губи
    /// при всяка пропусната заявка — и то точно у човека, който току-що е
    /// избрал какво да купи.
    /// </summary>
    Task<Result<AuthResult>> LoginAsync(
        LoginRequest request,
        string? ip,
        Guid? guestCartId = null,
        CancellationToken cancellationToken = default);

    Task<Result<AuthResult>> RefreshAsync(string? refreshToken, string? ip, CancellationToken cancellationToken = default);

    Task<Result<bool>> LogoutAsync(string? refreshToken, CancellationToken cancellationToken = default);

    Task<Result<UserDto>> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Смяна на паролата от самия потребител. `currentRefreshToken` е онзи от
    /// бисквитката: той остава жив, а всички останали сесии падат — човекът
    /// току-що е доказал кой е и няма причина да го изхвърляме от текущия таб.
    /// </summary>
    Task<Result<bool>> ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequest request,
        string? currentRefreshToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Заявка за нова парола. Винаги успява — отговорът не бива да издава
    /// дали имейлът съществува. Писмото се праща само ако има кому.
    /// </summary>
    Task<Result<bool>> ForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Приемане на покана: първата парола на поканен потребител.
    /// Работи само докато профилът още няма парола — иначе една стара покана
    /// в пощенска кутия би останала вечен заден вход.
    /// </summary>
    Task<Result<bool>> AcceptInviteAsync(
        AcceptInviteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Нулиране по токен. Отменя ВСИЧКИ сесии: щом се е стигнало дотук,
    /// паролата е била извън контрола на собственика.
    /// </summary>
    Task<Result<bool>> ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Регистрация от витрината (Етап 9). Създава профил с роля „Клиент“,
    /// праща писмо за потвърждение и ВЛИЗА веднага (Р85): потвърждението е
    /// отделно състояние, не врата пред магазина.
    ///
    /// Зает имейл не се казва на непознат — отказът е същият, какъвто получава
    /// и невалидна заявка, а истината влиза в дневника. Иначе формата за
    /// регистрация става справочник кои имейли имат профил.
    /// </summary>
    Task<Result<AuthResult>> RegisterAsync(
        RegisterRequest request,
        string? ip,
        Guid? guestCartId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Потвърждение на имейла по токен от писмото. Втори път върху вече
    /// потвърден имейл връща УСПЕХ: човекът е натиснал връзката два пъти, а
    /// състоянието, което иска, вече е налице.
    /// </summary>
    Task<Result<bool>> ConfirmEmailAsync(
        ConfirmEmailRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Ново писмо за потвърждение, с праг между две. Иска влязъл потребител:
    /// иначе бутонът е машина за разпращане към чужда пощенска кутия.
    /// </summary>
    Task<Result<bool>> ResendConfirmationAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
