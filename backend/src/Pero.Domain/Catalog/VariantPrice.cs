namespace Pero.Domain.Catalog;

/// <summary>
/// Цената, която посетителят вижда за един вариант.
///
/// Изнесено в домейна на Етап 10, защото количката стана ТРЕТИЯТ читател:
/// продуктовата страница, вариантите в панела и сега всеки ред в количката
/// трябва да отговорят на един и същ въпрос — отворен ли е прозорецът на
/// промоцията. Три преписа на това правило се разминават при първата промяна,
/// а разминаването тук значи количка, която показва една цена и плаща друга.
/// </summary>
public static class VariantPrice
{
    /// <summary>
    /// Отворен ли е прозорецът на промоцията. Празно начало или край значи
    /// „отворен от тази страна“, а крайният момент още е вътре.
    /// </summary>
    public static bool IsOnSale(
        decimal? promo, DateTimeOffset? ot, DateTimeOffset? do_, DateTimeOffset sega) =>
        promo is not null
        && (ot is not { } nachalo || sega >= nachalo)
        && (do_ is not { } kray || sega <= kray);

    /// <summary>
    /// До кога се брои, или `null`: няма промоция, не е започнала, свършила е
    /// или е без край. Едно правило за всяка страница, която ще показва
    /// оставащото време. Насрочената не излиза: предстоящо намаление не е
    /// публично.
    /// </summary>
    public static DateTimeOffset? ActiveUntil(
        decimal? promo, DateTimeOffset? ot, DateTimeOffset? do_, DateTimeOffset sega) =>
        IsOnSale(promo, ot, do_, sega) ? do_ : null;

    /// <summary>
    /// Промоционалната цена, когато прозорецът ѝ е отворен, инак редовната.
    ///
    /// Празно начало или край значи „отворен от тази страна“: промоция без
    /// краен срок е нормален случай, не грешка в данните.
    /// </summary>
    public static decimal Tekushta(
        decimal cena,
        decimal? promo,
        DateTimeOffset? ot,
        DateTimeOffset? do_,
        DateTimeOffset sega) =>
        IsOnSale(promo, ot, do_, sega) ? promo!.Value : cena;
}
