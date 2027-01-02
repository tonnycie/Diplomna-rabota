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

    /// <summary>
    /// Главната марка (WC „Parent Brand“), когато тази е подмарка. До 2 нива:
    /// подмарка не може да има свои подмарки — услугата отказва и трите
    /// нарушения. Без навигации нарочно: никой не чете дърво от марки, а
    /// пътища като при категориите тук няма. Чуждият ключ е Restrict —
    /// подмарките блокират изтриването на родителя, не падат с него (cascade
    /// върху самореференция SQL Server и бездруго забранява).
    /// </summary>
    public Guid? ParentId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>
    /// „Долното описание“ — текст ПОД продуктовия списък на марковата
    /// страница. Отделно поле от <see cref="Description"/> по същото решение
    /// като при категориите: горният текст е кратък увод, долният носи
    /// дългото SEO съдържание, без да бута решетката надолу.
    /// </summary>
    public string? BottomDescription { get; set; }

    /// <summary>
    /// Продължението на заглавието „Често задавани въпроси за …“. Пази се само
    /// частта, която човекът дописва — витрината сглобява цялото заглавие.
    /// </summary>
    public string? FaqTitle { get; set; }

    public string? MetaTitle { get; set; }

    public string? MetaDescription { get; set; }

    /// <summary>Логото, от медийната библиотека.</summary>
    public Guid? LogoMediaAssetId { get; set; }

    /// <summary>
    /// Широкият банер на марковата страница, отделен от логото: двете снимки
    /// са с различни пропорции и роли. Същата връзка към медийната
    /// библиотека, без чужд ключ — услугата проверява, че я има.
    /// </summary>
    public Guid? BannerMediaAssetId { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<ProductSeries> Series { get; set; } = [];

    public string AuditEntityType => AuditType;
}
