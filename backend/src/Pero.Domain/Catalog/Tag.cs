using Pero.Domain.Common;

namespace Pero.Domain.Catalog;

/// <summary>
/// Таг — третата ос: **намерението**, за какво се купува.
/// Виж <see cref="TagKind"/> за това защо трите вида са в една таблица.
/// </summary>
public class Tag : BaseEntity, IAuditable
{
    public const string AuditType = "tag";

    public TagKind Kind { get; set; } = TagKind.Occasion;

    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Уникален в рамките на вида. „Коледа“ може да е и повод, и свободен
    /// етикет с различно значение; адресът носи вида:
    /// `/podaraci/povod/koleda`.
    /// </summary>
    public string Slug { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? MetaTitle { get; set; }

    public string? MetaDescription { get; set; }

    public Guid? ImageMediaAssetId { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public string AuditEntityType => AuditType;
}
