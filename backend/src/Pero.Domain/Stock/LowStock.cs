namespace Pero.Domain.Stock;

/// <param name="Sku">Артикулният номер — онова, по което човек търси в склада.</param>
/// <param name="Nalichnost">Колко бройки има сега.</param>
/// <param name="Prag">Прагът на варианта; `null` значи „без предупреждение“.</param>
public readonly record struct NalichnostFakti(
    string? Sku,
    int Nalichnost,
    int? Prag);

/// <summary>
/// Кои варианти искат внимание и в какъв ред (Р150).
///
/// Прагът е на ВАРИАНТА (`LowStockThreshold`, от Етап 5), не общ за магазина:
/// един брой от писалка за 300 € е нормално, един брой от патрончета за 3 € е
/// пропуск. Вариант без праг не иска внимание — това е изричен избор на
/// търговеца, а не липса на настройка. Дали бройките изобщо се следят, е друг
/// въпрос и го решава <see cref="StockAvailability"/> (Р207).
/// </summary>
public static class LowStock
{
    /// <summary>Под прага ли е — тоест трябва ли някой да поръча още.</summary>
    public static bool PodPraga(NalichnostFakti fakti) =>
        fakti.Prag is { } prag && fakti.Nalichnost <= prag;

    /// <summary>Изчерпан — частен случай, който се показва отделно.</summary>
    public static bool Izcherpan(NalichnostFakti fakti) => fakti.Nalichnost <= 0;

    /// <summary>
    /// Спешността: колко далече е наличността под прага си.
    ///
    /// Нула и по-малко значи изчерпано — най-спешното. После идват онези,
    /// които са най-дълбоко под прага СИ, не онези с най-малко бройки:
    /// две от три е по-спешно от пет от двайсет, макар петте да са повече.
    /// </summary>
    public static double Speshnost(NalichnostFakti fakti)
    {
        if (fakti.Prag is not { } prag || prag <= 0)
        {
            return fakti.Nalichnost <= 0 ? 0d : double.MaxValue;
        }

        return (double)fakti.Nalichnost / prag;
    }

    /// <summary>
    /// Подредбата за писмото и за екрана: най-спешното най-горе, после по
    /// артикулен номер, за да е устойчива при равни стойности.
    /// </summary>
    public static IReadOnlyList<T> Podredi<T>(
        IEnumerable<T> redove,
        Func<T, NalichnostFakti> fakti) =>
        [.. redove
            .OrderBy(red => Speshnost(fakti(red)))
            .ThenBy(red => fakti(red).Sku ?? string.Empty, StringComparer.Ordinal)];
}
