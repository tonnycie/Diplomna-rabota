namespace Pero.Domain.Catalog;

/// <summary>
/// По кои оси се различава вариантът: по един ред на ос (решение Р39).
///
/// Вариантът не носи „цвят=черен, перо=F“ като текст. Текстът не може да се
/// филтрира, не може да се свърже с мострата на стойността и се разминава с
/// речника при първото преименуване.
///
/// Без `BaseEntity`, като `CategoryAttributes`: редът се създава и маха, не се
/// редактира. Смяна на оста значи друг вариант, не промяна на този.
/// </summary>
public class ProductVariantValue
{
    public Guid ProductVariantId { get; set; }

    public ProductVariant? ProductVariant { get; set; }

    /// <summary>Само атрибут с `IsVariantAxis`. Услугата отказва останалите.</summary>
    public Guid AttributeId { get; set; }

    public ProductAttribute? Attribute { get; set; }

    public Guid AttributeValueId { get; set; }

    public AttributeValue? AttributeValue { get; set; }
}
