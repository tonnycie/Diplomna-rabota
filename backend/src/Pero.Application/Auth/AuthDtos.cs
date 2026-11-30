using System.ComponentModel.DataAnnotations;

namespace Pero.Application.Auth;

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}

public record UserDto(
    Guid Id,
    string Email,
    string? FirstName,
    string? LastName,
    IReadOnlyList<string> Roles);

public record AuthResult(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserDto User);