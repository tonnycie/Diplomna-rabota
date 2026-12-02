using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Audit;

namespace Pero.Infrastructure.Audit;

public class AuditLogWriter : IAuditLog
{
    // Кирилицата се допуска, за да е четим JSON-ът в базата без разкодиране.
    // Ъгловите скоби и кавичките продължават да се екранират.
    private static readonly JsonSerializerOptions Nastroyki = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic),
    };

    private readonly IPeroDbContext _context;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTime _clock;

    public AuditLogWriter(IPeroDbContext context, ICurrentUser currentUser, IDateTime clock)
    {
        _context = context;
        _currentUser = currentUser;
        _clock = clock;
    }

    public void Add(
        string action,
        string? entityType = null,
        string? entityId = null,
        object? changes = null,
        Guid? userId = null,
        string? userEmail = null)
    {
        _context.AuditLogs.Add(new AuditLog
        {
            OccurredAt = _clock.Now,
            UserId = userId ?? _currentUser.UserId,
            UserEmail = userEmail ?? _currentUser.Email ?? "система",
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Changes = changes is null ? null : JsonSerializer.Serialize(changes, Nastroyki),
            Ip = _currentUser.Ip,
        });
    }
}
