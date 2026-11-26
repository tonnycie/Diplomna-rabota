using Pero.Application.Common.Models;

namespace Pero.Application.Auth;

public interface IAuthService
{
    Task<Result<AuthResult>> LoginAsync(LoginRequest request, string? ip, CancellationToken cancellationToken = default);

    Task<Result<AuthResult>> RefreshAsync(string? refreshToken, string? ip, CancellationToken cancellationToken = default);

    Task<Result<bool>> LogoutAsync(string? refreshToken, CancellationToken cancellationToken = default);

    Task<Result<UserDto>> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default);
}