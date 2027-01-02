namespace Pero.Domain.Blog;

/// <summary>
/// Състоянието на публикацията (решение 4): като при продукта, без скритото и
/// изчерпаното — статията не се продава.
///
/// Пази се като низ, но дневникът пише числото (Д16): ново състояние се
/// добавя НАЙ-ОТЗАД.
/// </summary>
public enum BlogPostStatus
{
    /// <summary>Пише се. В магазина се отваря само по адрес, с `noindex`.</summary>
    Draft,

    /// <summary>Видима в блога.</summary>
    Published,

    /// <summary>В кошчето. Връща се като чернова.</summary>
    Trashed,

    /// <summary>Написана, чака преглед. За магазина е като чернова, но не се отваря.</summary>
    PendingReview,

    /// <summary>С бъдеща дата в `ScheduledFor`; фоновата задача я публикува.</summary>
    Scheduled,
}
