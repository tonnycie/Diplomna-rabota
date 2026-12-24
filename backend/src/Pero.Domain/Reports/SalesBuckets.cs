namespace Pero.Domain.Reports;

/// <param name="Kofa">Първият ден на кофата: самият ден, понеделникът, първият на месеца.</param>
/// <param name="Oborot">Сумата на поръчките в кофата.</param>
/// <param name="Porachki">Броят поръчки.</param>
public readonly record struct SalesBucket(DateOnly Kofa, decimal Oborot, int Porachki);

/// <summary>
/// Редовете на графиката, с ПОПЪЛНЕНИ празни кофи (Етап 14).
///
/// Това е цялата причина класът да съществува. Заявка с `GROUP BY` връща само
/// дните, в които има поръчка — и графика, построена от тях, прескача тихите
/// дни. Резултатът е линия, която изглежда равна при магазин, който продава
/// през ден, и стръмна при магазин, който продава всеки ден.
///
/// Празният ден е факт, не липса на данни. Той влиза с нула.
///
/// Функцията е чиста и затова има тестове: границите на месеца и на седмицата
/// са мястото, където попълването се чупи — февруари, смяна на година, кофа,
/// която започва преди периода.
/// </summary>
public static class SalesBuckets
{
    /// <summary>
    /// Пълният ред от кофи между двете дати, с нули там, където няма продажби.
    ///
    /// Първата кофа се свежда назад (седмица, която започва преди периода,
    /// остава със своя понеделник), защото инак две съседни графики биха
    /// показали една и съща седмица на различни места.
    /// </summary>
    public static IReadOnlyList<SalesBucket> Popalni(
        Period period,
        string grupirane,
        IEnumerable<SalesBucket> namereni)
    {
        var vid = ReportGrouping.Poznato(grupirane) ? grupirane : ReportGrouping.Den;

        var poKofa = namereni
            .GroupBy(red => ReportPeriod.Kofa(red.Kofa, vid))
            .ToDictionary(
                grupa => grupa.Key,
                grupa => new SalesBucket(
                    grupa.Key,
                    grupa.Sum(red => red.Oborot),
                    grupa.Sum(red => red.Porachki)));

        var redove = new List<SalesBucket>();
        var tekushta = ReportPeriod.Kofa(period.Ot, vid);
        var kray = ReportPeriod.Kofa(period.Do, vid);

        while (tekushta <= kray)
        {
            redove.Add(poKofa.TryGetValue(tekushta, out var namerena)
                ? namerena
                : new SalesBucket(tekushta, 0m, 0));

            tekushta = ReportPeriod.Sledvashta(tekushta, vid);
        }

        return redove;
    }

    /// <summary>
    /// Най-високият оборот в реда — мащабът на графиката.
    ///
    /// Нула при празен ред: графика, чийто мащаб е нула, дели на нула при
    /// първото пресмятане на височина.
    /// </summary>
    public static decimal Vrah(IEnumerable<SalesBucket> redove)
    {
        var nay = 0m;

        foreach (var red in redove)
        {
            if (red.Oborot > nay)
            {
                nay = red.Oborot;
            }
        }

        return nay;
    }
}
