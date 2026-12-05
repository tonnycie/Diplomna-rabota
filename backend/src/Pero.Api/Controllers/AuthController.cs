using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pero.Application.Auth;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

[Route("api/auth")]
public class AuthController : ApiControllerBase
{
    private const string RefreshCookieName = "pero_refresh";

    private readonly IAuthService _auth;
    private readonly ICurrentUser _currentUser;
    private readonly IAuthorizationService _authorization;

    public AuthController(
        IAuthService auth,
        ICurrentUser currentUser,
        IAuthorizationService authorization)
    {
        _auth = auth;
        _currentUser = currentUser;
        _authorization = authorization;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Login)]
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

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId;

        if (userId is null)
        {
            return Fail(StatusCodes.Status401Unauthorized, "auth.no_user", "Няма влязъл потребител.");
        }

        // Бисквитката се подава, за да остане текущата сесия жива, докато
        // всички останали падат.
        var result = await _auth.ChangePasswordAsync(
            userId.Value,
            request,
            Request.Cookies[RefreshCookieName],
            cancellationToken);

        return result.Succeeded
            ? NoContent()
            : Fail(StatusCodes.Status400BadRequest, result.Code, result.Error);
    }

    /// <summary>
    /// Заявка за нова парола. Винаги 204, независимо дали имейлът съществува:
    /// различен отговор би превърнал формата в справочник кои имейли са
    /// регистрирани. Ограничаването на честотата идва в 1.8.
    /// </summary>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.PasswordReset)]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        await _auth.ForgotPasswordAsync(request, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Поканеният задава първата си парола. Публична по необходимост: човекът
    /// още не може да влезе, защото профилът му няма парола.
    /// </summary>
    [HttpPost("accept-invite")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Token)]
    public async Task<IActionResult> AcceptInvite(
        AcceptInviteRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _auth.AcceptInviteAsync(request, cancellationToken);

        return result.Succeeded
            ? NoContent()
            : Fail(StatusCodes.Status400BadRequest, result.Code, result.Error);
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Token)]
    public async Task<IActionResult> ResetPassword(
        ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _auth.ResetPasswordAsync(request, cancellationToken);

        return result.Succeeded
            ? NoContent()
            : Fail(StatusCodes.Status400BadRequest, result.Code, result.Error);
    }

    /// <summary>
    /// Кои политики важат за влезлия потребител. Панелът го пита това, за да
    /// не преписва правилата за достъп втори път в своя navigation.ts —
    /// истината остава една и е на сървъра.
    /// </summary>
    [HttpGet("permissions")]
    [Authorize]
    public async Task<IActionResult> Permissions()
    {
        var razresheni = new List<string>();

        foreach (var politika in Policies.All)
        {
            // Нарочно през IAuthorizationService, вместо да се четат ролите:
            // така отговорът минава през същата проверка като [Authorize] и
            // не може да каже „може“ за нещо, което после дава 403.
            var rezultat = await _authorization.AuthorizeAsync(User, politika);

            if (rezultat.Succeeded)
            {
                razresheni.Add(politika);
            }
        }

        return Ok(new { policies = razresheni });
    }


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

    private string? ClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}
