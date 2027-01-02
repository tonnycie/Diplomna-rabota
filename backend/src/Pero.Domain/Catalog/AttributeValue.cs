using Pero.Domain.Common;

namespace Pero.Domain.Catalog;

/// <summary>
/// Стойност от речника на атрибут: „F — средно-тънко“, „Черен лак и злато“.
/// </summary>
public class AttributeValue : BaseEntity, IAuditable
{
    public const string AuditType = "attribute_value";

    /// <summary>
    /// Таван на описанието. По-дълго от помощния текст на атрибута (512):
    /// бъдещата SEO употреба иска абзац, не изречение.
    /// </summary>
    public const int DescriptionMaxLength = 1000;

    public Guid AttributeId { get; set; }

    public ProductAttribute? Attribute { get; set; }

    /// <summary>Пълното име: „F — средно-тънко“.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Надписът върху бутона в селектора: „F“. Отделно от името нарочно —
    /// макетът показва бутон „F“ и етикет „Перо: F — средно-тънко“. Едно поле
    /// за двете дава или нечетим бутон, или безсмислен етикет.
    /// </summary>
    public string? ShortLabel { get; set; }

    /// <summary>Уникален в рамките на атрибута. Става стойност във филтъра: `?pero=f`.</summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>
    /// Мострата. Два цвята, защото „Черен лак и злато“ е лак плюс обков —
    /// макетът го рисува като градиент под 135°, а един hex не го описва.
    /// </summary>
    public string? SwatchHex { get; set; }

    public string? SwatchHex2 { get; set; }

    /// <summary>
    /// Снимка за покрития, които цвят не описва: дърво, карбон, гравиран
    /// метал. Няма чужд ключ към `MediaAssets` — същото съображение като при
    /// категориите: услугата проверява, че снимката я има.
    /// </summary>
    public Guid? SwatchMediaAssetId { get; set; }

    /// <summary>
    /// Описание на стойността, по образеца на WC „term description“. Залага
    /// се в базата отсега, но витрината НЕ го чете — SEO употребата му е
    /// отделна бъдеща задача. Дотогава се вижда само в панела.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Ръчна подредба. EF · F · M · B · BB е по дебелина; азбучният ред би
    /// дал B · BB · EF · F · M, тоест безсмислица за купувача.
    /// </summary>
    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public string AuditEntityType => AuditType;
}
