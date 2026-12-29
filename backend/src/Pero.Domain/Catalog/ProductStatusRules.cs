namespace Pero.Domain.Catalog;

/// <summary>
/// Какво значи състоянието за адреса на продукта.
///
/// Чиста функция, а не условие в заявка: правилото се чете на един екран и се
/// тества без база. EF не я превежда към SQL, затова продуктът се чете по
/// адрес, а правилото се пита след това.
/// </summary>
public static class ProductStatusRules
{
    /// <summary>
    /// Свален ли е от продажба, тоест дава ли адресът 410 вместо 404 (Р41,
    /// Р79, Р173, Р178, Р224).
    ///
    /// Скритият е свален винаги. Продуктът в кошчето, изчерпаният, очакващият
    /// преглед и насроченият са свалени само ако някога са били публикувани:
    /// тогава адресът им е в индекса. Чернова, стигнала дотам, никой отвън не
    /// е виждал, и „беше тук“ за нея би било лъжа.
    /// </summary>
    public static bool IsWithdrawn(ProductStatus status, DateTimeOffset? publishedAt) =>
        status switch
        {
            ProductStatus.Hidden => true,
            ProductStatus.Trashed
                or ProductStatus.Discontinued
                or ProductStatus.PendingReview
                or ProductStatus.Scheduled => publishedAt is not null,
            _ => false,
        };
}
