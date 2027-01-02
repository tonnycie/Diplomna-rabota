using Microsoft.AspNetCore.Identity;

namespace Pero.Domain.Identity;

public class AppRole : IdentityRole<Guid>
{
    /// <summary>
    /// Името на вида в дневника. Ролята не е IAuditable (правата живеят в
    /// друга таблица и автоматичният запис не би ги видял) — записите са
    /// изрични, с преди/след на правата.
    /// </summary>
    public const string AuditType = "role";

    public AppRole()
    {
    }

    public AppRole(string name) : base(name)
    {
    }

    public string? Description { get; set; }

    /// <summary>
    /// Вградена роля (четирите служебни + Клиент). Системната не се
    /// преименува, правата ѝ не се пипат от екрана „Роли“ и не се трие:
    /// кодът я познава по име (Roles.*), а правата ѝ идват от сееда.
    /// </summary>
    public bool IsSystem { get; set; }

    /// <summary>Правата на ролята — по ред на политика (задача „Потребители“).</summary>
    public ICollection<RolePolicy> Policies { get; set; } = [];
}
