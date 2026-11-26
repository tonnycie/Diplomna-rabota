using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Auth;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private const string RefreshCookieName = "pero_refresh";

    private readonly IAuthService _auth;
    private readonly ICurrentUser _currentUser;

    public AuthController(IAuthService auth, ICurrentUser currentUser)
    {
        _auth = auth;
        _currentUser = currentUser;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await _auth.LoginAsync(request, ClientIp(), cancellationToken);

        if (!result.Succeeded)
        {
            return Fail(StatusCodes.Status401Unauthorized, result.Code, result.Error);
        }

        return Ok(Issue(result.Value!));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        var cookie = Request.Cookies[RefreshCookieName];

        var result = await _auth.RefreshAsync(cookie, ClientIp(), cancellationToken);

        if (!result.Succeeded)
        {
            Response.Cookies.Delete(RefreshCookieName, CookieSettings(null));
            return Fail(StatusCodes.Status401Unauthorized, result.Code, result.Error);
        }

        return Ok(Issue(result.Value!));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await _auth.LogoutAsync(Request.Cookies[RefreshCookieName], cancellationToken);

        Response.Cookies.Delete(RefreshCookieName, CookieSettings(null));

        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId;

        if (userId is null)
        {
            return Fail(StatusCodes.Status401Unauthorized, "auth.no_user", "Няма влязъл потребител.");
        }

        var result = await _auth.GetByIdAsync(userId.Value, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : Fail(StatusCodes.Status404NotFound, result.Code, result.Error);
    }

    /// <summary>
    /// Временна крайна точка само за проверката на Етап 0 — доказва, че ролята
    /// пази достъпа (401 без токен, 403 с токен на Редактор). В Етап 1 отпада.
    /// </summary>
    [HttpGet("admin-check")]
    [Authorize(Roles = Roles.Administrator)]
    public IActionResult AdminCheck() => Ok(new { ok = true, role = Roles.Administrator });

    private object Issue(AuthResult result)
    {
        Response.Cookies.Append(
            RefreshCookieName,
            result.RefreshToken,
            CookieSettings(result.RefreshTokenExpiresAt));

        // Refresh токенът не влиза в тялото на отговора — само в бисквитката.
        // JavaScript не трябва да може да го прочете.
        return new
        {
            accessToken = result.AccessToken,
            accessTokenExpiresAt = result.AccessTokenExpiresAt,
            user = result.User,
        };
    }

    private static CookieOptions CookieSettings(DateTimeOffset? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api/auth",
        IsEssential = true,
        Expires = expiresAt,
    };

    private ObjectResult Fail(int statusCode, string? code, string? message)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = message,
        };

        problem.Extensions["code"] = code;

        return StatusCode(statusCode, problem);
    }

    private string? ClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}