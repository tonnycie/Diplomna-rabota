using Pero.Application.Audit;

namespace Pero.Application.Users;

/// <summary>
/// Ред в таблицата на панела. `Role` е единствено число нарочно: по решение
/// Р11 всеки потребител носи точно една роля. Identity допуска повече, но
/// магазинът не — „управител, който е и редактор“ не значи нищо.
/// </summary>
/// <param name="AvatarUrl">
/// Адресът на снимката на профила или null — тогава панелът рисува
/// вграденото SVG „човече“ (решение 15).
/// </param>
/// <param name="Orders">
/// Броят поръчки ПО ИМЕЙЛ по правилото на Р160: без „Отказана“ и „Върната“
/// и без кошчето — същото число, което ще брои и екранът „Клиенти“.
/// </param>
public record UserListItemDto(
    Guid Id,
    string Email,
    string Username,
    string? FirstName,
    string? LastName,
    string FullName,
    string? Role,
    bool IsActive,
    bool HasPassword,
    string? AvatarUrl,
    int Orders,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt);

/// <param name="TermsAcceptedAt">
/// Null за профили отпреди съгласията и за създадените с покана — панелът
/// пише „няма запис“ (решение 10).
/// </param>
public record UserDetailDto(
    Guid Id,
    string Email,
    string Username,
    string? FirstName,
    string? LastName,
    string FullName,
    string? Role,
    bool IsActive,
    bool HasPassword,
    Guid? AvatarMediaFileId,
    string? AvatarUrl,
    int Orders,
    DateTimeOffset? TermsAcceptedAt,
    DateTimeOffset? PrivacyAcceptedAt,
    bool NewsletterSubscribed,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt,
    int ActiveSessions,
    IReadOnlyList<AuditEntryDto> RecentActivity);

/// <summary>Броячите над таблицата (решение 2): само ролите с поне един човек.</summary>
public record UserRoleCountDto(string Role, int Count);

public record UserCountsDto(int Total, IReadOnlyList<UserRoleCountDto> Roles);

public class UserQuery
{
    /// <summary>Търси в имейла, потребителското име и имената наведнъж.</summary>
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

    /// <summary>
    /// Незадължително: празно значи, че сървърът го извежда от имейла по
    /// правилото от миграцията (решение 5).
    /// </summary>
    public string? Username { get; set; }
}

/// <summary>
/// Редакция от администратор. Потребителското име НАРОЧНО не е тук — сменя
/// го само самият човек от своя профил (решение 5, сървърно правило).
/// </summary>
public class UpdateUserRequest
{
    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    public string Role { get; set; } = string.Empty;

    /// <summary>Null маха снимката — връща вграденото SVG (решение 15).</summary>
    public Guid? AvatarMediaFileId { get; set; }
}
