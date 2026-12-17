namespace Pero.Domain.Catalog;

/// <summary>
/// Една цена, в сила от даден момент. Историята на цените (Етап 5) е
/// append-only: всеки ред казва каква е станала цената и кога.
/// </summary>
/// <param name="At">Моментът, от който цената е в сила.</param>
/// <param name="Price">Цената, която посетителят вижда — промоционалната,
/// когато е имало такава, инак редовната.</param>
public readonly record struct PricePoint(DateTimeOffset At, decimal Price);

/// <summary>
/// Правилото за зачертаната цена, като чиста функция.
///
/// Чл. 6а от Директива 98/6/ЕО (Omnibus), в България чл. 65а от ЗЗП: при
/// обявяване на намаление търговецът посочва и НАЙ-НИСКАТА цена, прилагана
/// през поне 30 дни преди намалението. Зачертаната цена не е маркетингово
/// решение — тя е точно това число, и показването на друго е нарушение.
///
/// Затова правилото не е „редовната цена“ (която всеки магазин може да вдигне
/// ден преди промоцията), а най-ниската от прозореца.
///
/// Три неща, които се пропускат, ако правилото се пише набързо:
///
/// 1. **Цената в сила В НАЧАЛОТО на прозореца също се брои.** Историята пази
///    промените, не дните: продукт, поскъпнал преди 60 дни и непипан оттогава,
///    няма нито един ред вътре в прозореца, а цената му е била в сила през
///    целия. Затова се взима и последният ред ПРЕДИ прозореца.
/// 2. **Днешната цена не е референция за себе си.** Ако най-ниската от
///    прозореца е самата текуща цена, намаление няма и зачертано няма.
/// 3. **Няма история → няма зачертана цена.** Нов продукт не може да е
///    намален: няма спрямо какво.
/// </summary>
public static class ReferencePrice
{
    /// <summary>Прозорецът на правилото: 30 дни назад.</summary>
    public static readonly TimeSpan Prozorec = TimeSpan.FromDays(30);

    /// <summary>
    /// Най-ниската цена, прилагана през прозореца. `null`, когато историята
    /// не покрива нито един момент от него.
    /// </summary>
    public static decimal? NayNiska(IEnumerable<PricePoint> istoriya, DateTimeOffset sega)
    {
        var nachalo = sega - Prozorec;
        var podredeni = istoriya.OrderBy(red => red.At).ToList();

        // Цената, в сила в началото на прозореца: последният ред преди него.
        // Без нея продукт без промени през последния месец няма референция, а
        // точно той е най-честият случай.
        decimal? predi = null;

        foreach (var red in podredeni)
        {
            if (red.At <= nachalo)
            {
                predi = red.Price;
            }
        }

        var vatre = podredeni
            .Where(red => red.At > nachalo && red.At <= sega)
            .Select(red => red.Price)
            .ToList();

        if (predi is { } zapochnala)
        {
            vatre.Add(zapochnala);
        }

        return vatre.Count == 0 ? null : vatre.Min();
    }

    /// <summary>
    /// Зачертаната цена за текущата цена, или `null`, когато зачертано не се
    /// полага. Показването на по-висока „редовна“ цена, която не е била в сила
    /// през прозореца, е точно нарушението, което правилото забранява.
    /// </summary>
    public static decimal? Zachertana(
        IEnumerable<PricePoint> istoriya,
        DateTimeOffset sega,
        decimal tekushta)
    {
        // Прозорецът е „30 дни ПРЕДИ намалението“, не „30 дни преди днес“, а
        // историята пази и реда, с който е станало самото намаление. Броен
        // заедно с останалите, той прави най-ниската цена равна на текущата и
        // зачертано не се полага НИКОГА веднага след намаление — тоест точно
        // когато се полага. Затова редовете, установили текущата цена, се
        // отрязват и прозорецът тече от момента, в който тя е влязла в сила.
        //
        // Единичните тестове не го хванаха, защото подаваха история БЕЗ реда
        // за текущата цена; базата го пише при всяка промяна.
        var podredeni = istoriya.OrderBy(red => red.At).ToList();
        var vlyazla = sega;

        for (var nomer = podredeni.Count - 1; nomer >= 0; nomer--)
        {
            if (podredeni[nomer].Price != tekushta)
            {
                break;
            }

            vlyazla = podredeni[nomer].At;
        }

        var predi = podredeni.Where(red => red.At < vlyazla);
        var nayNiska = NayNiska(predi, vlyazla);

        if (nayNiska is not { } referentna)
        {
            return null;
        }

        return referentna > tekushta ? referentna : null;
    }

    /// <summary>
    /// Процентът намаление, закръглен надолу. Закръглянето е надолу нарочно:
    /// „-19%“ при 19,6% е честно, „-20%“ при 19,6% не е.
    /// </summary>
    public static int? Procent(decimal? zachertana, decimal tekushta)
    {
        if (zachertana is not { } referentna || referentna <= 0 || referentna <= tekushta)
        {
            return null;
        }

        return (int)Math.Floor((referentna - tekushta) / referentna * 100m);
    }
}
