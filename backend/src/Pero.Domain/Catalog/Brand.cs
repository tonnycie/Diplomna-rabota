using Pero.Domain.Common;

namespace Pero.Domain.Catalog;

/// <summary>
/// Марка — Parker, Waterman, Lamy. Втората ос на таксономията.
///
/// Отделна от категорията, защото отговаря на друг въпрос: категорията казва
/// КАКВО е предметът, марката — ЧИЙ е. Един продукт има точно една от двете.
/// </summary>
public class Brand : BaseEntity, IAuditable
{
    public const string AuditType = "brand";

    public string Name { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? MetaTitle { get; set; }

    public string? MetaDescription { get; set; }

    /// <summary>Логото, от медийната библиотека.</summary>
    public Guid? LogoMediaAssetId { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<ProductSeries> Series { get; set; } = [];

    public string AuditEntityType => AuditType;
}
