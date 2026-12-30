namespace Pero.Application.Users;

/// <summary>
/// Ред от екрана „Роли“ (решение 8). `IsSystem` заключва реда: системната
/// роля не се преименува, правата ѝ не се пипат и не се трие.
/// </summary>
public record RoleRowDto(
    Guid Id,
    string Name,
    string? Description,
    bool IsSystem,
    int UsersCount,
    IReadOnlyList<string> Policies);

public class CreateRoleRequest
{
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string[] Policies { get; set; } = [];
}

/// <summary>
/// Редакция. Името НЕ се сменя (решение от заданието): то е ключът в
/// токените и в `UserRoles` — преименуване би оставило издадени токени със
/// стара роля, която вече не значи нищо.
/// </summary>
public class UpdateRoleRequest
{
    public string? Description { get; set; }

    public string[] Policies { get; set; } = [];
}
