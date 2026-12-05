namespace Pero.Application.Audit;

public record AuditEntryDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    Guid? UserId,
    string UserEmail,
    string Action,
    string? EntityType,
    string? EntityId,
    string? Changes,
    string? Ip);

/// <summary>
/// Филтрите на дневника. Клас, а не record, защото идва от адреса
/// (`[FromQuery]`) и свързването на модела иска присвоими свойства.
/// </summary>
public class AuditQuery
{
    /// <summary>
    /// Търси в имейла на изпълнителя. Дневникът пази имейла като стойност,
    /// а не като връзка към профила — затова редовете остават намираеми по
    /// имейл и след като самият профил е изтрит.
    /// </summary>
    public string? Search { get; set; }

    public DateTimeOffset? From { get; set; }

    public DateTimeOffset? To { get; set; }

    public Guid? UserId { get; set; }

    public string? Action { get; set; }

    public string? EntityType { get; set; }

    public string? EntityId { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 50;
}
