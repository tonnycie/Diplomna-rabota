namespace Pero.Application.Common.Models;

public record AccessToken(string Token, DateTimeOffset ExpiresAt);

/// <summary>
/// Refresh токенът се връща в два вида: чистият отива в бисквитката на
/// браузъра, хешът — в базата. Сървърът никога не пази чистия.
/// </summary>
public record RefreshTokenPair(string Token, string TokenHash, DateTimeOffset ExpiresAt);
