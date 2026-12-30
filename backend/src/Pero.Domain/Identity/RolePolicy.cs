using Pero.Domain.Common;

namespace Pero.Domain.Identity;

/// <summary>
/// Едно право на роля: ролята удовлетворява политиката (задача
/// „Потребители“, решение 8). Ред на роля и политика, не битова маска:
/// петте политики са в <see cref="Policies.All"/> и нов ред е нова
/// комбинация, без миграция.
///
/// Съставен ключ (RoleId, Policy) — една роля не носи едно право два пъти.
/// Статичната карта <see cref="Policies.RolesByPolicy"/> остава САМО като
/// източник за сееда; проверката при заявка чете оттук, с кеш.
/// </summary>
public class RolePolicy
{
    public Guid RoleId { get; set; }

    public AppRole? Role { get; set; }

    /// <summary>Име от <see cref="Policies.All"/>: „policy.catalog“ и т.н.</summary>
    public string Policy { get; set; } = string.Empty;
}
