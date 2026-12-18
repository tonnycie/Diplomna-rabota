namespace Pero.Application.Auth;

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}

/// <summary>Смяна на парола от влязъл потребител — иска текущата.</summary>
public class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = string.Empty;

    public string NewPassword { get; set; } = string.Empty;
}

public class ForgotPasswordRequest
{
    public string Email { get; set; } = string.Empty;
}

/// <summary>
/// Нулиране по токен от имейла. Имейлът идва заедно с токена, защото токенът
/// на Identity е подписан за конкретен потребител и сам не го назовава.
/// </summary>
public class ResetPasswordRequest
{
    public string Email { get; set; } = string.Empty;

    public string Token { get; set; } = string.Empty;

    public string NewPassword { get; set; } = string.Empty;
}

/// <summary>
/// Приемане на покана: човекът задава първата си парола по токена от
/// писмото. Същата форма като нулиране, но друг доставчик на токени и работи
/// само докато профилът още няма парола.
/// </summary>
public class AcceptInviteRequest
{
    public string Email { get; set; } = string.Empty;

    public string Token { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}

/// <summary>
/// Регистрация от витрината (Етап 9). Телефон няма нарочно (Р91): той е
/// задължителен при поръчка, защото куриерът го иска, а поле, което не е
/// нужно сега, е поле, което намалява регистрациите.
/// </summary>
public class RegisterRequest
{
    public string Email { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string? FirstName { get; set; }

    public string? LastName { get; set; }
}

/// <summary>
/// Потвърждение на имейла по токен от писмото. Същата форма като нулирането и
/// по същата причина: токенът на Identity е подписан за конкретен потребител,
/// но сам не го назовава.
/// </summary>
public class ConfirmEmailRequest
{
    public string Email { get; set; } = string.Empty;

    public string Token { get; set; } = string.Empty;
}

public record UserDto(
    Guid Id,
    string Email,
    string? FirstName,
    string? LastName,
    IReadOnlyList<string> Roles);

public record AuthResult(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserDto User);
