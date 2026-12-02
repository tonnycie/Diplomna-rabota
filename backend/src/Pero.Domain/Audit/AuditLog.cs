namespace Pero.Domain.Audit;

/// <summary>
/// Ред в дневника на действията. Пише се само — никога не се променя и не се
/// изтрива. Дневник, който може да се поправи, не доказва нищо.
/// Затова `AuditLog` нарочно не наследява `BaseEntity`: няма `UpdatedAt`,
/// защото няма update.
/// </summary>
public class AuditLog
{
    /// <summary>Guid v7 — носи времето в себе си, значи подрежда се по него.</summary>
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public DateTimeOffset OccurredAt { get; set; }

    /// <summary>Кой. Null за системно действие — фонова задача, сеед, миграция.</summary>
    public Guid? UserId { get; set; }

    /// <summary>
    /// Имейлът като стойност, не като връзка. Потребителят може да бъде
    /// изтрит; редът в дневника трябва да остане четим и след това.
    /// </summary>
    public string UserEmail { get; set; } = string.Empty;

    /// <summary>Какво: „user.created“, „auth.login_failed“.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>Вид на засегнатия запис: „user“. Null за действие без ентити.</summary>
    public string? EntityType { get; set; }

    public string? EntityId { get; set; }

    /// <summary>JSON само с променените полета: преди и след.</summary>
    public string? Changes { get; set; }

    public string? Ip { get; set; }
}
