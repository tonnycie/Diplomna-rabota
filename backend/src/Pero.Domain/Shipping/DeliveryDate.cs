using Pero.Domain.Common;

namespace Pero.Domain.Shipping;

/// <summary>
/// Кога клиентът получава пратката.
///
/// <paramref name="Ot"/> и <paramref name="Do"/> са еднакви, когато срокът е
/// точен; различни при диапазон („4–5 ноември“ от макета). Диапазонът се
/// получава от <c>LeadTimeDaysMax</c> на метода.
/// </summary>
public readonly record struct DeliveryWindow(DateOnly Ot, DateOnly Do)
{
    public bool EdinDen => Ot == Do;
}

/// <summary>
/// Датата на доставка (решение Р108).
///
/// Изчислява се, не се изписва. Checkout макетът го поставя на трето място
/// сред двайсетте си решения: „Получаваш в сряда, 4 ноември“ при всеки метод,
/// а не „1–2 работни дни“ някъде в условията. Причината е измерена — около
/// една пета изоставят заради бавна доставка, а НЕИЗВЕСТНАТА доставка се чете
/// като бавна.
///
/// Три неща влизат в сметката, и всяко от тях е било дефект в чужд магазин:
/// часът на приключване (поръчка в 23:00 не тръгва днес), почивните дни
/// (куриерът не кара в неделя) и официалните празници.
/// </summary>
public static class DeliveryDate
{
    /// <summary>
    /// Прозорецът на доставка.
    /// </summary>
    /// <param name="sega">
    /// Моментът на поръчката, с какъвто и да е offset (часовникът на сървъра
    /// дава UTC). Денят и часът се четат по българско време ТУК, а не от
    /// повикващия (Р242): превръщане, оставено на всеки повикващ, рано или
    /// късно се забравя — и магазинът обещава „днес“ два часа след склада.
    /// </param>
    /// <param name="minimumDni">Срок в РАБОТНИ дни, най-малко.</param>
    /// <param name="maksimumDni">Срок в работни дни, най-много; равен на минимума за точен срок.</param>
    /// <param name="chasNaPriklyuchvane">
    /// След кой час поръчката тръгва на следващия работен ден, по българско
    /// време. 16 значи „до 15:59 включително тръгва днес“.
    /// </param>
    public static DeliveryWindow Prozorec(
        DateTimeOffset sega,
        int minimumDni,
        int maksimumDni,
        int chasNaPriklyuchvane)
    {
        var den = ShopTime.DateOf(sega);

        // Празниците за толкова години, колкото покрива срокът: около 250
        // работни дни в година, плюс една за прехода през Нова година.
        var praznici = PrazniciZa(den.Year, den.Year + 1 + (Math.Max(minimumDni, maksimumDni) / 250));

        // Денят, в който пратката ТРЪГВА. Поръчка след часа, в почивен ден или
        // на празник тръгва на следващия работен ден.
        var tragva = den;

        if (ShopTime.HourOf(sega) >= chasNaPriklyuchvane || !BulgarianHolidays.ERabotenDen(tragva, praznici))
        {
            tragva = SledvashtRabotenDen(tragva, praznici);
        }

        var ot = DobaviRabotniDni(tragva, Math.Max(0, minimumDni), praznici);
        var do_ = DobaviRabotniDni(tragva, Math.Max(minimumDni, maksimumDni), praznici);

        return new DeliveryWindow(ot, do_);
    }

    /// <summary>
    /// Празниците за ДВЕ години наведнъж.
    ///
    /// Поръчка на 30 декември със срок два работни дни се доставя през януари
    /// на следващата година. Набор само за текущата година би пропуснал
    /// Нова година — и магазинът би обещал доставка на 1 януари.
    /// </summary>
    public static IReadOnlySet<DateOnly> PrazniciZa(int ot, int do_)
    {
        var vsichki = new HashSet<DateOnly>();

        for (var godina = ot; godina <= do_; godina++)
        {
            foreach (var den in BulgarianHolidays.Za(godina))
            {
                vsichki.Add(den);
            }
        }

        return vsichki;
    }

    /// <summary>
    /// Добавя работни дни. Нула дни значи СЪЩИЯ ден — срок „до два часа“ е
    /// законен случай за магазин с градска доставка, и правилото не бива да
    /// го превръща в „утре“.
    /// </summary>
    public static DateOnly DobaviRabotniDni(
        DateOnly ot,
        int dni,
        IReadOnlySet<DateOnly> praznici)
    {
        var den = ot;

        for (var broy = 0; broy < dni; broy++)
        {
            den = SledvashtRabotenDen(den, praznici);
        }

        return den;
    }

    private static DateOnly SledvashtRabotenDen(DateOnly ot, IReadOnlySet<DateOnly> praznici)
    {
        var den = ot.AddDays(1);

        // Таван срещу безкраен цикъл: по-дълга от три седмици неработна
        // поредица не съществува, а цикъл без изход в сметка за дата е
        // страница, която не се зарежда.
        for (var opit = 0; opit < 30 && !BulgarianHolidays.ERabotenDen(den, praznici); opit++)
        {
            den = den.AddDays(1);
        }

        return den;
    }
}
