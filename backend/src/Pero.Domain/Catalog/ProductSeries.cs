using Pero.Domain.Common;

namespace Pero.Domain.Catalog;

/// <summary>
/// Серия в рамките на марка — Jotter, Vector, IM, Sonnet, Duofold.
///
/// Решение Р20: отделна таблица, не стойност в марката и не обща с нея.
/// „Sonnet“ сам не значи нищо — Parker Sonnet значи. Освен това филтърът
/// „серия“ на категорийната страница трябва да се свива, когато марката е
/// избрана: с една таблица това е невъзможно.
///
/// При луксозните марки серията носи история, докато категорията носи
/// функция. Затова магазин, който продава чужди марки, се нуждае и от двете
/// — входовете към каталога са две групи: по тип и по серия.
/// </summary>
public class ProductSeries : BaseEntity, IAuditable
{
    public const string AuditType = "series";

    public Guid BrandId { get; set; }

    public Brand? Brand { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Уникален в рамките на МАРКАТА, не в целия магазин: две марки могат да
    /// имат серия с едно име, а адресът е `/marka/<марка>/<серия>`.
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
