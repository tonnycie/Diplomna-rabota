namespace Pero.Application.Auth;

public class LoginRequest
{
    /// <summary>
    /// Потребителско име ИЛИ имейл (решение 5). Полето пази името си
    /// „Email“, за да не се пипа нито една форма, която вече го праща;
    /// стойност с @ се търси по имейл, останалото — по потребителско име.
    /// </summary>
    public string Email { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// „Запомни ме“ (решение 13): с него refresh бисквитката е постоянна,
    /// без него — сесийна. True по подразбиране, защото панелът не праща
    /// полето и поведението му не бива да се промени.
    /// </summary>
    public bool RememberMe { get; set; } = true;
}

/// <summary>Смяна на парола от влязъл потребител — иска текущата.</summary>
public class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = string.Empty;

    public string NewPassword { get; set; } = string.Empty;
}

public class ForgotPasswordRequest
{
    /// <summary>
    /// Потребителско име ИЛИ имейл, както при входа (решение 14). Писмото
    /// винаги отива на имейла на профила; отговорът винаги е 204.
    /// </summary>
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
/// задължителен при поръчка, защото куриерът го иска. Името, фамилията и
/// потребителското име са задължителни от задача „Потребители“ (Р237,
/// отменя незадължителните имена от Р91 само тук).
/// </summary>
public class RegisterRequest
{
    public string Email { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    /// <summary>Малки латински букви, цифри и ._-, 3–30 знака (решение 5).</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>„Съгласен съм с общите условия“ — задължителна (решение 10).</summary>
    public bool AcceptTerms { get; set; }

    /// <summary>„Запознах се с политиката за поверителност“ — задължителна.</summary>
    public bool AcceptPrivacy { get; set; }

    /// <summary>
    /// „Абонирай ме за бюлетина“ — по избор. Формата я праща маркирана по
    /// подразбиране (решение на собственика); тук подразбирането е false,
    /// за да не абонира мълчаливо заявка, която не е казала нищо.
    /// </summary>
    public bool Newsletter { get; set; }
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
    string Username,
    string? FirstName,
    string? LastName,
    IReadOnlyList<string> Roles);

/// <param name="PersistentRefreshToken">
/// Изборът „Запомни ме“ (решение 13): казва на контролера дали бисквитката
/// да има краен срок, или да е сесийна. Пази се върху токена, за да оцелее
/// ротацията при /api/auth/refresh.
/// </param>
public record AuthResult(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    bool PersistentRefreshToken,
    UserDto User);
