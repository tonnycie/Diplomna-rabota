using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Common.Models;
using Pero.Application.Users;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Ролите с правата им (решение 8). Само за администратор: тук се решава кой
/// какво може в целия панел. Промяната на права важи от следващата заявка —
/// токенът носи само ролята, а политиката се оценява на сървъра.
/// </summary>
[Route("api/roles")]
[Authorize(Policy = Policies.Admin)]
public class RolesController : ApiControllerBase
{
    private readonly IRoleService _roli;

    public RolesController(IRoleService roli)
    {
        _roli = roli;
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await _roli.ListAsync(cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create(
        CreateRoleRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _roli.CreateAsync(request, cancellationToken), created: true);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        UpdateRoleRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _roli.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var rezultat = await _roli.DeleteAsync(id, cancellationToken);

        return rezultat.Succeeded
            ? NoContent()
            : Fail(Status(rezultat.Code), rezultat.Code, rezultat.Error);
    }

    private IActionResult Otgovor(Result<RoleRowDto> rezultat, bool created = false)
    {
        if (!rezultat.Succeeded)
        {
            return Fail(Status(rezultat.Code), rezultat.Code, rezultat.Error);
        }

        return created
            ? Created($"/api/roles/{rezultat.Value!.Id}", rezultat.Value)
            : Ok(rezultat.Value);
    }

    private static int Status(string? code) => code switch
    {
        "roles.not_found" => StatusCodes.Status404NotFound,

        // 409: заявката е валидна, но състоянието не позволява точно това.
        "roles.system_locked" or "roles.has_users" => StatusCodes.Status409Conflict,

        _ => StatusCodes.Status400BadRequest,
    };
}
