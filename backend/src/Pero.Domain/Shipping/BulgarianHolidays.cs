namespace Pero.Domain.Shipping;

/// <summary>
/// Официалните празници на България (чл. 154 от Кодекса на труда).
///
/// В ДОМЕЙНА, не в базата (решение Р109): празниците са закон, не търговска
/// настройка. Настройка би позволила на търговеца да „премахне“ 3 март, за да
/// обещае доставка един ден по-рано — а куриерът пак няма да я достави.
///
/// Подвижните празници зависят от ПРАВОСЛАВНИЯ Великден, не от католическия:
/// в България неработни са Разпети петък, Велика събота и двата дни Великден,
/// и те се местят всяка година.
/// </summary>
public static class BulgarianHolidays
{
    /// <summary>
    /// Неработните дни за дадена година: неподвижните по дата, подвижните
    /// около Великден и ПРЕМЕСТЕНИТЕ (Р243).
    ///
    /// 24 май се чества като Ден на светите братя Кирил и Методий; 6 септември
    /// и 22 септември са двата национални празника на Съединението и
    /// Независимостта. 26 декември е вторият ден на Коледа.
    /// </summary>
    public static IReadOnlySet<DateOnly> Za(int godina)
    {
        DateOnly[] nepodvizhni =
        [
            new(godina, 1, 1),    // Нова година
            new(godina, 3, 3),    // Освобождението на България
            new(godina, 5, 1),    // Ден на труда
            new(godina, 5, 6),    // Гергьовден, Ден на храбростта
            new(godina, 5, 24),   // Ден на светите братя Кирил и Методий
            new(godina, 9, 6),    // Съединението на България
            new(godina, 9, 22),   // Независимостта на България
            new(godina, 12, 24),  // Бъдни вечер
            new(godina, 12, 25),  // Рождество Христово
            new(godina, 12, 26),  // Втори ден на Коледа
        ];

        var dni = new HashSet<DateOnly>(nepodvizhni);

        var velikden = PravoslavenVelikden(godina);

        // Разпети петък и Велика събота са преди Великден, вторият ден —
        // след него. Четирите заедно са най-дългата неработна поредица в
        // годината и най-честата причина доставка да „закъснее“.
        dni.Add(velikden.AddDays(-2));
        dni.Add(velikden.AddDays(-1));
        dni.Add(velikden);
        dni.Add(velikden.AddDays(1));

        // Чл. 154, ал. 2 от КТ: празник в събота или неделя прави неработен
        // първия работен ден след себе си — без Великденските, които са в
        // събота и неделя по рождение. Пропускът обещаваше доставка в ден,
        // в който куриерът не работи, тоест грешеше в лошата посока.
        //
        // Празниците се обхождат по ред и всеки търси следващия ден, който не
        // е събота, неделя, празник или вече преместен: 25 и 26 декември в
        // събота и неделя местят на понеделник И вторник, а 1 май в събота —
        // на вторник, когато понеделникът е Великденски. Еднократните дни на
        // Министерския съвет не се предвиждат: те се обявяват всяка година.
        foreach (var praznik in nepodvizhni)
        {
            if (!EPochivenDen(praznik))
            {
                continue;
            }

            var premesten = praznik.AddDays(1);

            while (EPochivenDen(premesten) || dni.Contains(premesten))
            {
                premesten = premesten.AddDays(1);
            }

            dni.Add(premesten);
        }

        return dni;
    }

    /// <summary>
    /// Работен ден ли е: не е събота, не е неделя и не е неработен ден от
    /// набора — официален празник или преместен почивен ден.
    /// </summary>
    public static bool ERabotenDen(DateOnly den, IReadOnlySet<DateOnly> praznici) =>
        den.DayOfWeek != DayOfWeek.Saturday
        && den.DayOfWeek != DayOfWeek.Sunday
        && !praznici.Contains(den);

    private static bool EPochivenDen(DateOnly den) =>
        den.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>
    /// Православният Великден по григорианския календар.
    ///
    /// Алгоритъмът на Гаус за юлианската Пасха, после 13 дни разлика за
    /// XX и XXI век. Числото 13 важи до 2099 г.; алгоритъм без тази константа
    /// иска преобразуване между календари, което не се побира в една функция.
    /// </summary>
    public static DateOnly PravoslavenVelikden(int godina)
    {
        var a = godina % 4;
        var b = godina % 7;
        var c = godina % 19;
        var d = ((19 * c) + 15) % 30;
        var e = ((2 * a) + (4 * b) - d + 34) % 7;
        var mesec = (d + e + 114) / 31;
        var den = ((d + e + 114) % 31) + 1;

        // Юлианска дата, преведена в григорианска.
        return new DateOnly(godina, mesec, den).AddDays(13);
    }
}
