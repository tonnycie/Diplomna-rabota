namespace Pero.Domain.Seo;

/// <summary>
/// Пренасочване от стар адрес към нов. Решение № 10 от домейн модела и Р23
/// от Етап 3: промяната на slug записва 301, вместо да остави 404.
///
/// Нарочно **не** наследява `BaseEntity`: записът е append-only и няма
/// `UpdatedAt` — същото съображение като при `AuditLogs` от Етап 1. Едно
/// изключение: свиването на верига обновява `ToPath` на съществуващ ред, но
/// това не е редакция на събитие, а поправка на указател.
///
/// Защо сега, а не с витрината в Етап 7: таблицата трябва да се пълни от
/// деня, в който slug-овете започват да се менят. Старите адреси вече ще са
/// в индекса на търсачките и наваксване няма — няма откъде да се разбере
/// какъв е бил адресът преди три промени.
/// </summary>
public class UrlRedirect
{
    public const string ReasonCategorySlug = "category.slug_changed";
    public const string ReasonBrandSlug = "brand.slug_changed";
    public const string ReasonSeriesSlug = "series.slug_changed";
    public const string ReasonTagSlug = "tag.slug_changed";
    public const string ReasonProductSlug = "product.slug_changed";

    /// <summary>Сменено кратко име на публикация, която някога е била навън (задача „Блог“).</summary>
    public const string ReasonBlogPostSlug = "blog_post.slug_changed";

    /// <summary>
    /// Ред, въведен от човек (Етап 6.5). Различава се от останалите,
    /// защото само той не може да бъде възстановен от другаде: случайно
    /// изтрит автоматичен ред се появява наново при следващата смяна на slug,
    /// а ръчният идва от списъка на пренесения сайт.
    /// </summary>
    public const string ReasonManual = "manual";

    public Guid Id { get; set; }

    /// <summary>
    /// Старият път, с водеща наклонена черта и без домейн:
    /// `/kategoriya/pisalki-s-pero`. Уникален — един адрес не може да сочи
    /// на две места.
    /// </summary>
    public string FromPath { get; set; } = string.Empty;

    public string ToPath { get; set; } = string.Empty;

    /// <summary>
    /// 301 по подразбиране: постоянно преместване, при което търсачката
    /// пренася сигнала към новия адрес. 302 остава възможен за временни
    /// случаи — например кампанийна страница, която после се връща.
    /// </summary>
    public int StatusCode { get; set; } = 301;

    /// <summary>
    /// Защо е направено пренасочването. Служи при разследване: „защо този
    /// адрес сочи там“ е въпрос, който се задава месеци по-късно.
    /// </summary>
    public string Reason { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}
