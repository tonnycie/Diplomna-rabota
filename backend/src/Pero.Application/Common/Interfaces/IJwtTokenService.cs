using Pero.Application.Common.Models;

namespace Pero.Application.Common.Interfaces;

public interface IJwtTokenService
{
    AccessToken CreateAccessToken(Guid userId, string email, IEnumerable<string> roles);

    RefreshTokenPair CreateRefreshToken();

    string HashRefreshToken(string token);
}