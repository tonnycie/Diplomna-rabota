namespace Pero.Domain.Audit;

/// <summary>
/// Имената на действията. Низове на едно място, защото по тях се филтрира —
/// а печатна грешка в низ, разпръснат по услугите, прави запис, който никой
/// филтър няма да намери и никой тест няма да хване.
/// </summary>
public static class AuditActions
{
    public const string LoginSucceeded = "auth.login";
    public const string LoginFailed = "auth.login_failed";
    public const string LoginBlocked = "auth.login_blocked";
    public const string LoginInactive = "auth.login_inactive";
    public const string Logout = "auth.logout";

    /// <summary>
    /// Refresh токен, подаден втори път. Не е обикновена грешка — значи, че
    /// някой има копие на токена, и затова пада цялата верига.
    /// </summary>
    public const string TokenReused = "auth.token_reused";

    /// <summary>Наставките на автоматичните записи.</summary>
    public const string Created = "created";
    public const string Updated = "updated";
    public const string Deleted = "deleted";

    /// <summary>Изричните действия — за филтъра в панела и за тестовете.</summary>
    public static readonly string[] Explicit =
    [
        LoginSucceeded,
        LoginFailed,
        LoginBlocked,
        LoginInactive,
        Logout,
        TokenReused,
    ];

    /// <summary>„user“ + „created“ → „user.created“.</summary>
    public static string For(string entityType, string change) => $"{entityType}.{change}";
}
