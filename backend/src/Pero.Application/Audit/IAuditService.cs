using Pero.Application.Common.Models;

namespace Pero.Application.Audit;

public interface IAuditService
{
    Task<PagedResult<AuditEntryDto>> SearchAsync(
        AuditQuery query,
        CancellationToken cancellationToken = default);
}
