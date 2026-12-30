namespace Pero.Domain.Identity;

/// <summary>
/// Refresh токен. В базата влиза само хешът — ако базата изтече,
/// записите в нея не вършат работа. Точно както при паролите.
/// </summary>
public class RefreshToken
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public AppUser? User { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string? CreatedByIp { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public string? ReplacedByTokenHash { get; set; }

    /// <summary>
    /// Изборът „Запомни ме“ (решение 13). Пази се върху самия токен, защото
    /// `/api/auth/refresh` го ротира и издава бисквитката наново — без
    /// запазен избор първото подновяване би направило сесийната бисквитка
    /// постоянна. True по подразбиране: панелът не праща полето и поведението
    /// му не се променя.
    /// </summary>
    public bool Persistent { get; set; } = true;

    public bool IsRevoked => RevokedAt is not null;

    /// <summary>
    /// Токенът е бил ротиран — издаден е наследник, защото законният
    /// собственик го е използвал.
    /// Това отличава двата вида отменен токен, а те искат различна реакция:
    /// ротиран и подаден втори път значи копие у някой друг (собственикът
    /// държи наследника и няма защо да подава стария), докато отменен без
    /// наследник значи изход, смяна на парола или деактивиране — очаквано,
    /// и другото устройство просто още не знае.
    /// </summary>
    public bool WasRotated => ReplacedByTokenHash is not null;

    public bool IsExpired(DateTimeOffset now) => ExpiresAt <= now;

    public bool IsUsable(DateTimeOffset now) => !IsRevoked && !IsExpired(now);
}