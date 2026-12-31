namespace Pero.Domain.Common;

/// <summary>
/// Денят в магазина е български (Р202). Базата пази моменти в UTC, а човекът
/// избира дни. Превръщането е само тук, на сървъра: браузърът може да е в
/// друга зона.
/// </summary>
public static class ShopTime
{
    private static readonly TimeZoneInfo Zona =
        TimeZoneInfo.FindSystemTimeZoneById("Europe/Sofia");

    /// <summary>Кой ден е в България в този момент.</summary>
    public static DateOnly DateOf(DateTimeOffset moment) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, Zona).DateTime);

    /// <summary>
    /// Колко е часът в България в този момент — за часа на приключване
    /// (Р242): „до 16:00“ е обещание по часовника на склада, не по UTC.
    /// </summary>
    public static int HourOf(DateTimeOffset moment) =>
        TimeZoneInfo.ConvertTime(moment, Zona).Hour;

    /// <summary>Денят и часът в България в този момент — за „Изготвено на …“ в PDF.</summary>
    public static DateTime LocalOf(DateTimeOffset moment) =>
        TimeZoneInfo.ConvertTime(moment, Zona).DateTime;

    /// <summary>00:00:00 българско време, в UTC.</summary>
    public static DateTimeOffset StartOfDay(DateOnly date) =>
        KamUtc(date, TimeOnly.MinValue);

    /// <summary>
    /// 23:59:59 българско време, в UTC. Цяла секунда, а не последният тик:
    /// моментът се чете и от JavaScript, който знае само милисекунди.
    /// </summary>
    public static DateTimeOffset EndOfDay(DateOnly date) =>
        KamUtc(date, new TimeOnly(23, 59, 59));

    // Часовникът се мести в 3 и в 4 през нощта, затова полунощ и 23:59:59
    // съществуват точно веднъж във всеки ден.
    private static DateTimeOffset KamUtc(DateOnly den, TimeOnly chas) =>
        new(TimeZoneInfo.ConvertTimeToUtc(den.ToDateTime(chas), Zona));
}
