namespace Pero.Domain.Orders;

/// <summary>
/// Състоянието на поръчката — докъде е стигнала СТОКАТА.
///
/// Пази се като НИЗ, по същата причина като `ProductStatus` от Етап 5: число
/// прави дневника нечетим, а вмъкване на стойност в средата на enum-а тихо
/// сменя значението на вече записаните редове.
/// </summary>
public static class OrderStatus
{
    /// <summary>Току-що създадена. Още никой не я е погледнал.</summary>
    public const string Nova = "New";

    /// <summary>Търговецът я е видял и приел. Стоката се подготвя.</summary>
    public const string Prieta = "Accepted";

    /// <summary>Предадена на куриера.</summary>
    public const string Izpratena = "Shipped";

    /// <summary>Клиентът я е получил.</summary>
    public const string Dostavena = "Delivered";

    /// <summary>Отказана — от клиента или от търговеца.</summary>
    public const string Otkazana = "Cancelled";

    /// <summary>
    /// Върната след доставка (Етап 13).
    ///
    /// Образецът иска „отказана / върната“ като СЪСТОЯНИЯ на поръчката, не
    /// като отделен документ. Отделен документ за връщане (RMA) е пълна
    /// система с приемане, оглед и решение — друг проект.
    /// </summary>
    public const string Vrasteno = "Returned";

    public static readonly string[] Vsichki =
    [
        Nova,
        Prieta,
        Izpratena,
        Dostavena,
        Otkazana,
        Vrasteno,
    ];
}

/// <summary>
/// Състоянието на ПЛАЩАНЕТО — отделно поле (решение Р129).
///
/// Поръчка с банков превод е „Нова“ и „Чака плащане“ едновременно (Р118).
/// Едно общо поле би значело състояние „Платена, но неизпратена“ — тоест две
/// различни неща, натъпкани в една колона, и отчет, който не може да отговори
/// на „кои поръчки чакат пари“.
/// </summary>
public static class PaymentStatus
{
    /// <summary>Чака: банков превод, който още не е постъпил, или 3-D Secure.</summary>
    public const string Chaka = "Pending";

    /// <summary>Парите са при търговеца.</summary>
    public const string Plateno = "Paid";

    /// <summary>
    /// Плаща се при получаване. НЕ е „чака“: нищо не се чака от клиента сега,
    /// и поръчката тръгва веднага.
    /// </summary>
    public const string PriPoluchavane = "OnDelivery";

    /// <summary>Банката отказа.</summary>
    public const string Otkazano = "Declined";

    /// <summary>Върнати пари.</summary>
    public const string Vrasteno = "Refunded";

    public static readonly string[] Vsichki =
    [
        Chaka,
        Plateno,
        PriPoluchavane,
        Otkazano,
        Vrasteno,
    ];
}

/// <summary>
/// Разрешените преходи между състоянията (решение Р128).
///
/// Таблицата влиза ВЕДНАГА, макар Етап 12 да създава само `Нова`: това е
/// правило на домейна, не екран. Записана по-късно, тя би трябвало да се
/// сверява с вече направени преходи — а дотогава някой вече ще е върнал
/// доставена поръчка в „Нова“ от падащо меню.
///
/// Трите неща, които таблицата налага:
///
/// — **напред се върви само с една крачка**: „Нова“ не става „Доставена“, без
///   да мине през „Изпратена“, защото складът пише движение на всяка крачка;
/// — **отказ е възможен до предаването на куриера**, не след него: пратка в
///   движение се ВРЪЩА, а това е друго състояние и друг документ (Етап 13);
/// — **от крайните състояния няма изход.** Поръчка, която е доставена или
///   отказана, е приключил документ.
/// </summary>
public static class OrderStatusTransitions
{
    private static readonly Dictionary<string, string[]> Razresheni = new(StringComparer.Ordinal)
    {
        [OrderStatus.Nova] = [OrderStatus.Prieta, OrderStatus.Otkazana],
        [OrderStatus.Prieta] = [OrderStatus.Izpratena, OrderStatus.Otkazana],
        [OrderStatus.Izpratena] = [OrderStatus.Dostavena],

        // Етап 13 добави връщането. Етап 12 писа тук, че доставената поръчка е
        // окончателна и връщането е „отделен документ“ — предположение, което
        // образецът отменя: той иска „отказана / върната“ като СЪСТОЯНИЯ.
        [OrderStatus.Dostavena] = [OrderStatus.Vrasteno],

        [OrderStatus.Otkazana] = [],
        [OrderStatus.Vrasteno] = [],
    };

    public static bool Mozhe(string ot, string kam) =>
        Razresheni.TryGetValue(ot, out var celi)
        && celi.Contains(kam, StringComparer.Ordinal);

    /// <summary>
    /// Накъде може да тръгне поръчка в това състояние. Панелът рисува точно
    /// този списък като бутони — така менюто не може да предложи преход,
    /// който сървърът после отказва.
    /// </summary>
    public static IReadOnlyList<string> Otvsyakade(string ot) =>
        Razresheni.TryGetValue(ot, out var celi) ? celi : [];

    /// <summary>
    /// Приключила ли е поръчката. Нужно е и на отчетите: доставените се броят,
    /// отказаните — не.
    /// </summary>
    public static bool Kraino(string sastoyanie) =>
        sastoyanie is OrderStatus.Otkazana or OrderStatus.Vrasteno;

    /// <summary>
    /// Защо преходът не става — на български, за екрана.
    ///
    /// Отделно от <see cref="Mozhe"/>, защото отказът без причина кара
    /// търговеца да щрака напосоки, докато намери бутона, който работи.
    /// </summary>
    public static string Prichina(string ot, string kam)
    {
        if (Mozhe(ot, kam))
        {
            return string.Empty;
        }

        if (Kraino(ot))
        {
            return ot == OrderStatus.Vrasteno
                ? "Върнатата поръчка е приключила."
                : "Отказаната поръчка е приключила.";
        }

        if (ot == OrderStatus.Dostavena)
        {
            return "Доставената поръчка може само да бъде върната.";
        }

        if (kam == OrderStatus.Otkazana && ot == OrderStatus.Izpratena)
        {
            return "Пратка при куриера не се отказва, а се връща — това е друг документ.";
        }

        return ot switch
        {
            OrderStatus.Nova => "Поръчката първо се приема.",
            OrderStatus.Prieta => "Поръчката първо се предава на куриера.",
            _ => "Този преход не е разрешен.",
        };
    }
}
