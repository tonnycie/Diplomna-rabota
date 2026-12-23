using System.Globalization;

namespace Pero.Domain.Orders;

/// <summary>
/// Номерът на поръчката (решение Р123).
///
/// `PERO-2026-000123`: представка, година и пореден номер в рамките на
/// годината, с водещи нули.
///
/// Защо не GUID: клиентът го диктува по телефона. „Поръчка 3f2a8c91-…“ не се
/// казва на глас и не се записва на лист.
///
/// Защо не чист пореден номер: `PERO-7` издава, че магазинът е продал седем
/// неща. Годината нулира брояча всеки януари и прави същото число безобидно.
///
/// Защо шест цифри: сто хиляди поръчки в година са повече, отколкото този
/// магазин ще направи, а по-малко цифри биха значели преливане, което се
/// забелязва чак в деня, в който стане.
/// </summary>
public static class OrderNumber
{
    public const string Prefiks = "PERO";

    /// <summary>Колко цифри има поредният номер.</summary>
    public const int Cifri = 6;

    public static string Sastavi(int godina, int poreden)
    {
        if (godina is < 2000 or > 9999)
        {
            throw new ArgumentOutOfRangeException(
                nameof(godina),
                godina,
                "Годината в номера на поръчка е четири цифри.");
        }

        if (poreden < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(poreden),
                poreden,
                "Поредният номер започва от единица.");
        }

        var cifri = poreden.ToString(CultureInfo.InvariantCulture);

        // Номер, прелял над шест цифри, НЕ се реже и не гърми: той остава
        // уникален, само че по-дълъг. Изключение тук би спряло магазина в
        // най-натоварения му ден, а дълъг номер пречи единствено на
        // подравняването в таблица.
        return $"{Prefiks}-{godina}-{cifri.PadLeft(Cifri, '0')}";
    }

    /// <summary>
    /// Разбор на номер обратно на година и пореден.
    ///
    /// Нужен е на страницата „Готово“ и на търсенето в панела: човек, който
    /// диктува номер по телефона, греши — и проверката „това номер ли е
    /// изобщо“ трябва да е на едно място.
    /// </summary>
    public static bool OpitayRazbor(string? nomer, out int godina, out int poreden)
    {
        godina = 0;
        poreden = 0;

        if (string.IsNullOrWhiteSpace(nomer))
        {
            return false;
        }

        var chasti = nomer.Trim().ToUpperInvariant().Split('-');

        if (chasti.Length != 3 || chasti[0] != Prefiks)
        {
            return false;
        }

        return int.TryParse(chasti[1], NumberStyles.None, CultureInfo.InvariantCulture, out godina)
            && godina is >= 2000 and <= 9999
            && int.TryParse(chasti[2], NumberStyles.None, CultureInfo.InvariantCulture, out poreden)
            && poreden >= 1;
    }

    /// <summary>
    /// Номер ли изглежда това изобщо.
    ///
    /// Крайната точка го пита, преди да отиде до базата: заявка с „abc“ не
    /// заслужава обиколка за данни.
    /// </summary>
    public static bool Prilicha(string? nomer) => OpitayRazbor(nomer, out _, out _);
}
