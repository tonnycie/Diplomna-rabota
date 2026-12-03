using Pero.Application.Common.Models;

namespace Pero.Application.Auth;

public interface IAuthService
{
    Task<Result<AuthResult>> LoginAsync(LoginRequest request, string? ip, CancellationToken cancellationToken = default);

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
}
