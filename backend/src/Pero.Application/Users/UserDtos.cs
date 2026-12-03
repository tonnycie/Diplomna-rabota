using Pero.Application.Audit;

namespace Pero.Application.Users;

/// <summary>
/// Ред в таблицата на панела. `Role` е единствено число нарочно: по решение
/// Р11 всеки потребител носи точно една от трите роли. Identity допуска
/// повече, но магазинът не — „управител, който е и редактор“ не значи нищо.
/// </summary>
public record UserListItemDto(
    Guid Id,
    string Email,
    string? FirstName,
    string? LastName,
    string FullName,
    string? Role,
    bool IsActive,
    bool HasPassword,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt);

public record UserDetailDto(
    Guid Id,
    string Email,
    string? FirstName,
    string? LastName,
    string FullName,
    string? Role,
    bool IsActive,
    bool HasPassword,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt,
    int ActiveSessions,
    IReadOnlyList<AuditEntryDto> RecentActivity);

public class UserQuery
{
    /// <summary>Търси в имейла и в имената наведнъж.</summary>
    public string? Search { get; set; }

    public string? Role { get; set; }

    public bool? IsActive { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 25;
}

/// <summary>
/// Нов потребител. Нарочно без поле за парола — решение Р9: администраторът
/// никога не я вижда, а човекът си я задава сам по връзката от поканата.
/// </summary>
public class CreateUserRequest
{
    public string Email { get; set; } = string.Empty;

    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    public string Role { get; set; } = string.Empty;
}

public class UpdateUserRequest
{
    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    public string Role { get; set; } = string.Empty;
}
