using Pero.Domain.Common;

namespace Pero.Domain.Catalog;

/// <summary>Периодът на промоцията като моменти. Празно значи „без граница“.</summary>
public readonly record struct SalePeriod(DateTimeOffset? StartsAt, DateTimeOffset? EndsAt)
{
    /// <summary>
    /// Двете дати от панела → моменти (Р202).
    ///
    /// Дата, която не е сменена, пази записания момент. Инак промоция,
    /// пусната днес в 13:55, при следващия запис би започнала от 00:00, тоест
    /// историята би твърдяла, че цената е важала, преди да е съществувала.
    ///
    /// Празно начало при зададен край значи „от сега“ и моментът се записва:
    /// от него тръгва правилото за 30-те дни.
    /// </summary>
    public static SalePeriod FromDates(
        DateOnly? from, DateOnly? to, SalePeriod stored, DateTimeOffset now) =>
        new(
            from is { } ot
                ? SashtiyatDen(stored.StartsAt, ot) ?? ShopTime.StartOfDay(ot)
                : to is null ? null : now,
            to is { } do_
                ? SashtiyatDen(stored.EndsAt, do_) ?? ShopTime.EndOfDay(do_)
                : null);

    private static DateTimeOffset? SashtiyatDen(DateTimeOffset? zapisan, DateOnly den) =>
        zapisan is { } moment && ShopTime.DateOf(moment) == den ? moment : null;
}
