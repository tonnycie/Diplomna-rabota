namespace Pero.Domain.Blog;

/// <summary>
/// Какво значи състоянието за адреса на статията. Огледало на
/// `ProductStatusRules`: правилото се чете на един екран и се тества без база.
/// </summary>
public static class BlogPostStatusRules
{
    /// <summary>
    /// Свалена ли е, тоест дава ли адресът 410 вместо 404. В кошчето,
    /// очакващата преглед и насрочената са свалени само ако някога са били
    /// публикувани: тогава адресът им е бил навън. Черновата — никога.
    /// </summary>
    /// <summary>
    /// Отваря ли се адресът в магазина (5.1): публикуваната и черновата (с
    /// `noindex`, за преглед преди публикуване) — като продукта. Всичко друго е
    /// 404 или 410 по <see cref="IsWithdrawn"/>.
    /// </summary>
    public static bool VMagazina(BlogPostStatus status) =>
        status is BlogPostStatus.Published or BlogPostStatus.Draft;

    /// <remarks>„Лична“ (решение 1) е като очакващата преглед: 410 само ако някога е била публикувана.</remarks>
    public static bool IsWithdrawn(BlogPostStatus status, DateTimeOffset? publishedAt) =>
        status switch
        {
            BlogPostStatus.Trashed
                or BlogPostStatus.PendingReview
                or BlogPostStatus.Scheduled
                or BlogPostStatus.Private => publishedAt is not null,
            _ => false,
        };
}
