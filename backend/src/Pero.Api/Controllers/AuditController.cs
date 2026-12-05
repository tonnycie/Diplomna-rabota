using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Audit;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Дневникът на действията. Само за администратор: съдържа имейли и IP
/// адреси, тоест лични данни, и показва кой какво е правил.
/// </summary>
[Route("api/audit")]
[Authorize(Policy = Policies.Admin)]
public class AuditController : ApiControllerBase
{
    private readonly IAuditService _audit;

    public AuditController(IAuditService audit)
    {
        _audit = audit;
    }

    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] AuditQuery query,
        CancellationToken cancellationToken) =>
        Ok(await _audit.SearchAsync(query, cancellationToken));
}
