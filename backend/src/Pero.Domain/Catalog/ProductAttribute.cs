using Pero.Domain.Common;

namespace Pero.Domain.Catalog;

/// <summary>
/// Атрибут — **четвъртата ос: свойството**. Цвят, дебелина на перото,
/// материал, размери.
///
/// Това е оста, която конкурентът е направил на категория: един негов продукт
/// носи 24 категории, от които нито една не е продуктов тип. Свойството е
/// филтър и спецификация, никога подкатегория — иначе купувачът не може да
/// комбинира две свойства, а трябва да избере едно.
///
/// Класът се нарича `ProductAttribute`, а не `Attribute`: второто е
/// `System.Attribute` и всеки файл, който ползва и двете, би писал пълни
/// имена. Таблицата остава `Attributes`.
/// </summary>
public class ProductAttribute : BaseEntity, IAuditable
{
    public const string AuditType = "attribute";

    /// <summary>
    /// null значи „не се показва в спецификациите“. Нарочно позволено: цветът
    /// е филтър и ос, но в таблицата със спецификации няма работа — там вече
    /// го има в името на варианта.
    /// </summary>
    public Guid? AttributeGroupId { get; set; }

    public AttributeGroup? Group { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Уникален. Става име на параметър във филтъра: `?pero=f`. Смяната му
    /// чупи запазени и споделени връзки с филтри — но пренасочване няма,
    /// защото параметър не е страница.
    /// </summary>
    public string Slug { get; set; } = string.Empty;

    public AttributeInputKind InputKind { get; set; } = AttributeInputKind.Select;

    /// <summary>
    /// Ос на вариация (решение № 2 от домейн модела). Отделен флаг от вида,
    /// защото не всеки списък е ос: „материал“ е списък, но не ос.
    /// </summary>
    public bool IsVariantAxis { get; set; }

    /// <summary>Показва ли се във филтрите на категорийната страница.</summary>
    public bool IsFilterable { get; set; }

    /// <summary>
    /// Обяснението в „?“ до филтъра: „EF е най-тънкото, B — най-широкото.
    /// Стъб перото пише широко надолу и тънко настрани — за калиграфия.“
    /// Задължителен за ос и за филтър (решение Р31).
    /// </summary>
    public string? HelpText { get; set; }

    /// <summary>Само за <see cref="AttributeInputKind.Number"/>: `мм`, `г`, `мл`.</summary>
    public string? Unit { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<AttributeValue> Values { get; set; } = [];

    public string AuditEntityType => AuditType;
}
