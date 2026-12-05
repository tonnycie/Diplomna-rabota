using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Common.Models;
using Pero.Application.Users;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Управление на потребители. Само за администратор — това е мястото, където
/// се дава и отнема достъп до целия панел.
/// </summary>
[Route("api/users")]
[Authorize(Policy = Policies.Admin)]
public class UsersController : ApiControllerBase
{
    private readonly IUserService _users;

    public UsersController(IUserService users)
    {
        _users = users;
    }

    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] UserQuery query,
        CancellationToken cancellationToken) =>
        Ok(await _users.SearchAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _users.GetAsync(id, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create(
        CreateUserRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _users.CreateAsync(request, cancellationToken));

    [HttpPost("{id:guid}/resend-invite")]
    public async Task<IActionResult> ResendInvite(Guid id, CancellationToken cancellationToken) =>
        BezSadarzhanie(await _users.ResendInviteAsync(id, cancellationToken));

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        UpdateUserRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _users.UpdateAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken) =>
        BezSadarzhanie(await _users.SetActiveAsync(id, active: false, cancellationToken));

    [HttpPost("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken) =>
        BezSadarzhanie(await _users.SetActiveAsync(id, active: true, cancellationToken));

    [HttpPost("{id:guid}/revoke-sessions")]
    public async Task<IActionResult> RevokeSessions(Guid id, CancellationToken cancellationToken) =>
        BezSadarzhanie(await _users.RevokeSessionsAsync(id, cancellationToken));

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(Status(rezultat.Code), rezultat.Code, rezultat.Error);

    private IActionResult BezSadarzhanie(Result<bool> rezultat) => rezultat.Succeeded
        ? NoContent()
        : Fail(Status(rezultat.Code), rezultat.Code, rezultat.Error);

    private static int Status(string? code) => code switch
    {
        "users.not_found" => StatusCodes.Status404NotFound,

        // 409, не 400: заявката е напълно валидна, но състоянието на
        // системата не позволява точно това. 400 би казал на панела да
        // подчертае поле, а тук няма грешно поле.
        "users.self_deactivate" or "users.self_role_change" or "users.last_admin"
            or "users.already_active"
            => StatusCodes.Status409Conflict,

        _ => StatusCodes.Status400BadRequest,
    };
}
