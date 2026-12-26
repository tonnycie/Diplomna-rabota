namespace Pero.Domain.Orders;

/// <summary>
/// Накъде пътува пратката. Низ, както <see cref="OrderStatus"/>: число прави
/// дневника нечетим.
/// </summary>
public static class ShipmentDirection
{
    /// <summary>Към клиента.</summary>
    public const string KamKlienta = "Outbound";

    /// <summary>Обратно към магазина, с нова товарителница.</summary>
    public const string Obratno = "Return";

    public static readonly string[] Vsichki = [KamKlienta, Obratno];
}

/// <summary>
/// Докъде е стигнала ЕДНА пратка. Отделно от състоянието на поръчката, защото
/// поръчка с два пакета може да има един доставен и един на път (Р181).
///
/// Правила за преходите още няма: пратка засега не се създава от никого.
/// Влизат със задачата за товарителницата, когато се знае кой ги задвижва.
/// </summary>
public static class ShipmentStatus
{
    /// <summary>Записана е, но още не е дадена на куриера.</summary>
    public const string Sazdadena = "Created";

    /// <summary>Предадена на куриера.</summary>
    public const string Izpratena = "Shipped";

    /// <summary>Получена.</summary>
    public const string Dostavena = "Delivered";

    /// <summary>Отказана, преди да е получена.</summary>
    public const string Otkazana = "Cancelled";

    public static readonly string[] Vsichki =
    [
        Sazdadena,
        Izpratena,
        Dostavena,
        Otkazana,
    ];
}
