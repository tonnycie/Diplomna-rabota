namespace Pero.Domain.Reports;

/// <summary>
/// Как се групират редовете на отчета по време.
///
/// Низ, по същата причина като `OrderStatus` и `ProductStatus`: стойността
/// влиза в адреса и в името на свалян файл, а число там не казва нищо.
/// </summary>
public static class ReportGrouping
{
    public const string Den = "day";

    public const string Sedmica = "week";

    public const string Mesec = "month";

    public static readonly string[] Vsichki = [Den, Sedmica, Mesec];

    public static bool Poznato(string? grupirane) =>
        grupirane is not null && Vsichki.Contains(grupirane, StringComparer.Ordinal);
}

/// <param name="Ot">Първият ден от периода, включително.</param>
/// <param name="Do">Последният ден, включително.</param>
public readonly record struct Period(DateOnly Ot, DateOnly Do)
{
    /// <summary>Колко дни покрива периодът. Еднодневен период е 1, не 0.</summary>
    public int Dni => Do.DayNumber - Ot.DayNumber + 1;
}

/// <summary>
/// Периодът на отчета и неговият предшественик (Етап 14).
///
/// Две неща живеят тук, защото се чупят заедно:
///
/// **Колко дълъг е периодът.** „Последните 7 дни“ включва ДНЕС: човекът, който
/// го избира сутринта, иска да види и снощните поръчки. Значи началото е преди
/// шест дни, не преди седем.
///
/// **С какво се сравнява.** С предходния РАВЕН период (Р162), не с „миналата
/// седмица“ по календар. Сравнение, което мери шест дни с осем, казва неверни
/// проценти — и то точно в екран, чиято цел е да каже дали нещо се подобрява.
/// </summary>
public static class ReportPeriod
{
    /// <summary>Периодите, които екранът предлага.</summary>
    public static readonly int[] Vazmozhni = [7, 30, 90];

    public const int PoPodrazbirane = 30;

    /// <summary>
    /// Таван за „Персонален“: 10 години (10 × 366 дни, задача „Анализи → От
    /// началото“, решение 3). Над година графиката е по седмица или месец, а
    /// файлът — по избрания вид ред, затова дългият период вече не е шум.
    /// „От началото“ е без таван: то е цялата история, колкото и да е дълга.
    /// </summary>
    public const int MaksimalniDni = 3660;

    public static bool PoznatBroyDni(int dni) => dni >= 1 && dni <= MaksimalniDni;

    /// <summary>
    /// „Последните N дни“ към двойка дати, с ДНЕШНИЯ ден вътре.
    /// </summary>
    public static Period PosledniDni(DateOnly dnes, int dni)
    {
        var broy = Math.Clamp(dni, 1, MaksimalniDni);

        return new Period(dnes.AddDays(-(broy - 1)), dnes);
    }

    /// <summary>
    /// Предходният равен период — завършва в деня ПРЕДИ началото на текущия.
    ///
    /// Без застъпване: ден, който се брои и в двата периода, прави сравнението
    /// по-добро, отколкото е.
    /// </summary>
    public static Period Predishniyat(Period period)
    {
        var kray = period.Ot.AddDays(-1);

        return new Period(kray.AddDays(-(period.Dni - 1)), kray);
    }

    /// <summary>
    /// В коя кофа попада денят.
    ///
    /// Седмицата започва в ПОНЕДЕЛНИК: българската работна седмица е такава, а
    /// отчет, в който седмицата започва в неделя, разцепва всеки уикенд на две.
    /// Месецът се свежда до първия си ден.
    /// </summary>
    public static DateOnly Kofa(DateOnly den, string grupirane) => grupirane switch
    {
        ReportGrouping.Sedmica => den.AddDays(-PonedelnikOtmestvane(den)),
        ReportGrouping.Mesec => new DateOnly(den.Year, den.Month, 1),
        _ => den,
    };

    /// <summary>Следващата кофа — за попълването на празните.</summary>
    public static DateOnly Sledvashta(DateOnly kofa, string grupirane) => grupirane switch
    {
        ReportGrouping.Sedmica => kofa.AddDays(7),
        ReportGrouping.Mesec => kofa.AddMonths(1),
        _ => kofa.AddDays(1),
    };

    /// <summary>
    /// Автоматично групиране по дължина на периода.
    ///
    /// Деветдесет точки на графика с ширина 600 пиксела са по-малко от седем
    /// пиксела на точка — тоест шум. Над 92 дни се групира по седмици, над
    /// година — по месеци.
    /// </summary>
    public static string PodrazbiranoGrupirane(int dni) => dni switch
    {
        > 366 => ReportGrouping.Mesec,
        > 92 => ReportGrouping.Sedmica,
        _ => ReportGrouping.Den,
    };

    private static int PonedelnikOtmestvane(DateOnly den) =>
        ((int)den.DayOfWeek + 6) % 7;
}
