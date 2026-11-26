using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Identity;

namespace Pero.Application.Auth;

public class AuthService : IAuthService
{
    private readonly IPeroDbContext _context;
    private readonly UserManager<AppUser> _userManager;
    private readonly IJwtTokenService _tokens;
    private readonly IDateTime _clock;

    public AuthService(
        IPeroDbContext context,
        UserManager<AppUser> userManager,
        IJwtTokenService tokens,
        IDateTime clock)
    {
        _context = context;
        _userManager = userManager;
        _tokens = tokens;
        _clock = clock;
    }

    public async Task<Result<AuthResult>> LoginAsync(
        LoginRequest request,
        string? ip,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);

        // Едно и също съобщение за непознат имейл и за грешна парола. Иначе
        // формата за вход се превръща в справочник кои имейли съществуват.
        if (user is null || !user.IsActive)
        {
            return Result<AuthResult>.Failure("auth.invalid_credentials", "Грешен имейл или парола.");
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            return Result<AuthResult>.Failure(
                "auth.locked_out",
                "Профилът е временно блокиран след няколко неуспешни опита. Опитай пак по-късно.");
        }

        if (!await _userManager.CheckPasswordAsync(user, request.Password))
        {
            await _userManager.AccessFailedAsync(user);
            return Result<AuthResult>.Failure("auth.invalid_credentials", "Грешен имейл или парола.");
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        return Result<AuthResult>.Success(await IssueAsync(user, ip, cancellationToken));
    }

    public async Task<Result<AuthResult>> RefreshAsync(
        string? refreshToken,
        string? ip,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return Result<AuthResult>.Failure("auth.no_refresh_token", "Липсва refresh токен.");
        }

        var hash = _tokens.HashRefreshToken(refreshToken);

        var stored = await _context.RefreshTokens
            .Include(token => token.User)
            .FirstOrDefaultAsync(token => token.TokenHash == hash, cancellationToken);

        if (stored is null)
        {
            return Result<AuthResult>.Failure("auth.invalid_refresh_token", "Невалиден refresh токен.");
        }

        var now = _clock.Now;

        // Повторна поява на вече отменен токен значи, че някой има копие.
        // Цялата верига пада — и крадецът, и истинският собственик влизат наново.
        if (stored.IsRevoked)
        {
            await RevokeAllForUserAsync(stored.UserId, now, cancellationToken);
            return Result<AuthResult>.Failure("auth.token_reuse", "Токенът вече е бил използван. Влез наново.");
        }

        if (stored.IsExpired(now))
        {
            return Result<AuthResult>.Failure("auth.expired_refresh_token", "Refresh токенът е изтекъл.");
        }

        if (stored.User is null || !stored.User.IsActive)
        {
            return Result<AuthResult>.Failure("auth.invalid_refresh_token", "Невалиден refresh токен.");
        }

        return Result<AuthResult>.Success(
            await IssueAsync(stored.User, ip, cancellationToken, replacing: stored));
    }

    public async Task<Result<bool>> LogoutAsync(
        string? refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return Result<bool>.Success(true);
        }

        var hash = _tokens.HashRefreshToken(refreshToken);

        var stored = await _context.RefreshTokens
            .FirstOrDefaultAsync(token => token.TokenHash == hash, cancellationToken);

        if (stored is not null && !stored.IsRevoked)
        {
            stored.RevokedAt = _clock.Now;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return Result<bool>.Success(true);
    }

    public async Task<Result<UserDto>> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            return Result<UserDto>.Failure("auth.user_not_found", "Потребителят не е намерен.");
        }

        var roles = await _userManager.GetRolesAsync(user);

        return Result<UserDto>.Success(Map(user, roles));
    }

    private async Task<AuthResult> IssueAsync(
        AppUser user,
        string? ip,
        CancellationToken cancellationToken,
        RefreshToken? replacing = null)
    {
        var roles = await _userManager.GetRolesAsync(user);
        var access = _tokens.CreateAccessToken(user.Id, user.Email ?? string.Empty, roles);
        var refresh = _tokens.CreateRefreshToken();
        var now = _clock.Now;

        _context.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refresh.TokenHash,
            ExpiresAt = refresh.ExpiresAt,
            CreatedAt = now,
            CreatedByIp = ip,
        });

        if (replacing is not null)
        {
            replacing.RevokedAt = now;
            replacing.ReplacedByTokenHash = refresh.TokenHash;
        }

        user.LastLoginAt = now;

        await _context.SaveChangesAsync(cancellationToken);

        return new AuthResult(
            access.Token,
            access.ExpiresAt,
            refresh.Token,
            refresh.ExpiresAt,
            Map(user, roles));
    }

    private async Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var active = await _context.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in active)
        {
            token.RevokedAt = now;
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    private static UserDto Map(AppUser user, IList<string> roles) =>
        new(user.Id, user.Email ?? string.Empty, user.FirstName, user.LastName, [.. roles]);
}
