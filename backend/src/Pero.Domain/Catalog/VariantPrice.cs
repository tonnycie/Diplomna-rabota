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
        DateTimeOffset sega)
    {
        if (promo is not { } promoCena)
        {
            return cena;
        }

        if (ot is { } nachalo && sega < nachalo)
        {
            return cena;
        }

        if (do_ is { } kray && sega > kray)
        {
            return cena;
        }

        return promoCena;
    }
}
