using Pero.Domain.Common;

namespace Pero.Domain.Catalog;

/// <summary>
/// Група за спецификациите: „Писане“, „Материал и изработка“, „Размери“.
///
/// Групата е само за ПОКАЗВАНЕ — редът на филтрите идва от връзката с
/// категорията, не оттук. Без групи спецификацията е списък от двайсет реда
/// без ред, а проучването иска таблица, по която може да се сравнява.
/// </summary>
public class AttributeGroup : BaseEntity, IAuditable
{
    public const string AuditType = "attribute_group";

    public string Name { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    public ICollection<ProductAttribute> Attributes { get; set; } = [];

    public string AuditEntityType => AuditType;
}
