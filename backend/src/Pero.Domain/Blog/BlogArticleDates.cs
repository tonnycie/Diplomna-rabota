using Pero.Domain.Common;

namespace Pero.Domain.Blog;

/// <summary>Датите на статията в магазина (5.3).</summary>
public static class BlogArticleDates
{
    /// <summary>
    /// „Обновена“ се пише само ако денят е друг — по София (Р202), не по UTC:
    /// поправена правописна грешка час след публикуването не е новина.
    /// `null` — не се пише. Промяна отпреди публикуването (черновата е
    /// писана дълго) също не е обновяване.
    /// </summary>
    public static DateTimeOffset? Obnovena(DateTimeOffset publishedAt, DateTimeOffset? updatedAt) =>
        updatedAt is { } koga && ShopTime.DateOf(koga) > ShopTime.DateOf(publishedAt) ? koga : null;
}
