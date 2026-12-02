using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;

namespace Pero.Application.Audit;

public class AuditService : IAuditService
{
    private readonly IPeroDbContext _context;

    public AuditService(IPeroDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<AuditEntryDto>> SearchAsync(
        AuditQuery query,
        CancellationToken cancellationToken = default)
    {
        // AsNoTracking: дневникът се чете само. Проследяването би държало
        // всеки прочетен ред в паметта без никаква полза.
        var redove = _context.AuditLogs.AsNoTracking();

        if (query.From is not null)
        {
            redove = redove.Where(red => red.OccurredAt >= query.From);
        }

        if (query.To is not null)
        {
            redove = redove.Where(red => red.OccurredAt <= query.To);
        }

        if (query.UserId is not null)
        {
            redove = redove.Where(red => red.UserId == query.UserId);
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            redove = redove.Where(red => red.Action == query.Action);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            redove = redove.Where(red => red.EntityType == query.EntityType);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityId))
        {
            redove = redove.Where(red => red.EntityId == query.EntityId);
        }

        var obshto = await redove.CountAsync(cancellationToken);

        var stranica = await redove
            // Id-то е Guid v7 и носи времето, затова е стабилен втори
            // критерий: редове от една и съща транзакция имат еднакъв
            // OccurredAt и без него страниците биха се разминавали.
            .OrderByDescending(red => red.OccurredAt)
            .ThenByDescending(red => red.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(red => new AuditEntryDto(
                red.Id,
                red.OccurredAt,
                red.UserId,
                red.UserEmail,
                red.Action,
                red.EntityType,
                red.EntityId,
                red.Changes,
                red.Ip))
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditEntryDto>(stranica, query.Page, query.PageSize, obshto);
    }
}
