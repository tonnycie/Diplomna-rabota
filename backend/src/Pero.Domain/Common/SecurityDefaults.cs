namespace Pero.Domain.Common;

/// <summary>
/// Числа, свързани със сигурността, които трябва да са едни и същи на
/// няколко места. Живот на токена, записан в конфигурацията на Identity и
/// преписан в текста на имейла, рано или късно се разминава — и писмото
/// обещава час, когато токенът е умрял за петнайсет минути.
/// </summary>
public static class SecurityDefaults
{
    /// <summary>
    /// Колко живее токенът за нулиране на парола. Кратко нарочно: връзката
    /// стои в пощенска кутия, а пощенските кутии се компрометират.
    /// Важи за всички токени на Identity — поканата за нов потребител иска
    /// по-дълъг живот и получава свой доставчик в 1.7.
    /// </summary>
    public static readonly TimeSpan PasswordResetTokenLifespan = TimeSpan.FromHours(1);

    /// <summary>
    /// Име на доставчика на токени за покани. Нужен е отделен, защото
    /// `DataProtectionTokenProviderOptions` е една за всички токени на
    /// Identity — нулиране и покана не могат да живеят различно през нея.
    /// </summary>
    public const string InviteTokenProvider = "PeroInvite";

    /// <summary>
    /// Целта, с която токенът се подписва. Токен, издаден за покана, не
    /// минава като токен за нулиране и обратно.
    /// </summary>
    public const string InvitePurpose = "invite";

    /// <summary>
    /// Поканата чака човек да отвори пощата си — час не стига. Седем дни е
    /// компромисът: достатъчно, за да не изтече преди да я видят, и
    /// достатъчно кратко, за да не стои вечно в пощенска кутия.
    /// </summary>
    public static readonly TimeSpan InviteTokenLifespan = TimeSpan.FromDays(7);

    // --- Потвърждение на имейла (Етап 9) ----------------------------------

    /// <summary>
    /// Име на доставчика на токени за потвърждение на имейл. Свой, по същата
    /// причина като поканата: `DataProtectionTokenProviderOptions` е една за
    /// всички токени на Identity.
    /// </summary>
    public const string EmailConfirmationTokenProvider = "PeroConfirm";

    /// <summary>
    /// Седем дни, като поканата и по същата причина: връзката чака човек да
    /// отвори пощата си. Час е достатъчен за нулиране на парола, защото там
    /// човекът току-що е поискал писмото и го чака; потвърждението идва
    /// неканено, заедно с поръчка или регистрация, и се отваря по-късно.
    /// </summary>
    public static readonly TimeSpan EmailConfirmationTokenLifespan = TimeSpan.FromDays(7);

    /// <summary>
    /// Колко се чака между две писма за потвърждение. Без праг бутонът
    /// „изпрати пак“ е машина за разпращане към чужда пощенска кутия: имейлът
    /// може да е чужд, а натискането не иска нищо освен влязъл профил.
    /// </summary>
    public static readonly TimeSpan EmailConfirmationResendDelay = TimeSpan.FromMinutes(2);
}
