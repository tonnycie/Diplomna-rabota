using Pero.Domain.Common;

namespace Pero.Domain.Reports;

/// <summary>
/// Кои групирания позволява периодът (задача „Анализи“, 1.2).
///
/// `hour` е отделен вид и НЕ е в `ReportGrouping.Vsichki`: `SalesBuckets` и
/// `ReportPeriod.Kofa` работят с дати и час не бива да стига до тях.
/// </summary>
public static class ReportGroups
{
    public const string Chas = "hour";

    /// <summary>Всички, които „Анализи“ познава — за проверката на адреса.</summary>
    public static readonly string[] Vsichki =
        [Chas, ReportGrouping.Den, ReportGrouping.Sedmica, ReportGrouping.Mesec];

    /// <summary>
    /// Разрешените за период с толкова дни. Един ден е само по час: една точка
    /// не е графика. Над година дните са над 366 точки — шум, затова отпадат.
    /// </summary>
    public static IReadOnlyList<string> Razresheni(int dni) => dni switch
    {
        <= 1 => [Chas],
        <= 7 => [ReportGrouping.Den],
        <= 31 => [ReportGrouping.Den, ReportGrouping.Sedmica],
        <= 366 => [ReportGrouping.Den, ReportGrouping.Sedmica, ReportGrouping.Mesec],
        _ => [ReportGrouping.Sedmica, ReportGrouping.Mesec],
    };

    public static string PoPodrazbirane(int dni) => dni switch
    {
        <= 1 => Chas,
        <= 92 => ReportGrouping.Den,
        <= 366 => ReportGrouping.Sedmica,
        _ => ReportGrouping.Mesec,
    };

    /// <summary>
    /// Поисканото, ако е разрешено; иначе подразбирането, без грешка: човекът
    /// сменя периода, а старото групиране остава в адреса.
    /// </summary>
    public static string Izberi(int dni, string? poiskano) =>
        poiskano is not null && Razresheni(dni).Contains(poiskano, StringComparer.Ordinal)
            ? poiskano
            : PoPodrazbirane(dni);
}

/// <summary>Един ред от поръчка, сведен до онова, което графиката иска.</summary>
/// <param name="Moment">Кога е поръчката (UTC).</param>
/// <param name="OrderId">За броенето на РАЗЛИЧНИ поръчки в кофата.</param>
/// <param name="Broyki">Бройките на реда.</param>
/// <param name="Chisto">Чистата стойност на реда (<see cref="NetLines"/>).</param>
public readonly record struct ReportLine(DateTimeOffset Moment, Guid OrderId, int Broyki, decimal Chisto);

/// <param name="Nachalo">Първият ден в кофата, изрязан до периода.</param>
/// <param name="Kray">Последният ден в кофата, изрязан до периода.</param>
/// <param name="Chas">Часът 0–23 по българско време; само при групиране по час.</param>
/// <param name="Broyki">Разпродадени бройки.</param>
/// <param name="Chisto">Чисти продажби.</param>
/// <param name="Porachki">Различни поръчки.</param>
public readonly record struct ReportPoint(
    DateOnly Nachalo,
    DateOnly Kray,
    int? Chas,
    int Broyki,
    decimal Chisto,
    int Porachki);

/// <summary>
/// Точките на графиката в „Анализи“ (1.3): бройки, чисти продажби и поръчки
/// във всяка кофа, с нули в празните.
///
/// Поръчките са РАЗЛИЧНИ поръчки, затова кофата се строи от редовете, а не
/// се сумира от готови броеве: поръчка с три продукта е една поръчка.
///
/// Първата и последната седмица (месец) показват само дните в периода:
/// прозорчето на графиката казва „1–6 декември“, а не „30 ноември – 6
/// декември“, щом 30 ноември не е избран.
/// </summary>
public static class ReportPoints
{
    public static IReadOnlyList<ReportPoint> Postroy(
        Period period,
        string grupirane,
        IEnumerable<ReportLine> redove)
    {
        var vsichki = redove as IReadOnlyCollection<ReportLine> ?? redove.ToList();

        if (grupirane == ReportGroups.Chas)
        {
            return PoChas(period, vsichki);
        }

        var vid = ReportGrouping.Poznato(grupirane) ? grupirane : ReportGrouping.Den;

        var poKofa = vsichki
            .Select(red => (Kofa: ReportPeriod.Kofa(ShopTime.DateOf(red.Moment), vid), Red: red))
            .GroupBy(par => par.Kofa)
            .ToDictionary(grupa => grupa.Key, grupa => grupa.Select(par => par.Red).ToList());

        var tochki = new List<ReportPoint>();
        var tekushta = ReportPeriod.Kofa(period.Ot, vid);
        var kray = ReportPeriod.Kofa(period.Do, vid);

        while (tekushta <= kray)
        {
            var sledvashta = ReportPeriod.Sledvashta(tekushta, vid);
            var nachalo = tekushta < period.Ot ? period.Ot : tekushta;
            var posleden = sledvashta.AddDays(-1);
            var krayNaKofata = posleden > period.Do ? period.Do : posleden;

            tochki.Add(Tochka(
                nachalo,
                krayNaKofata,
                null,
                poKofa.TryGetValue(tekushta, out var namereni) ? namereni : []));

            tekushta = sledvashta;
        }

        return tochki;
    }

    /// <summary>
    /// Винаги 24 кофи, 0–23 по българско време. При смяната на часа есента
    /// повтореният час се събира в една кофа, а пролетта липсващият е нула.
    /// </summary>
    private static List<ReportPoint> PoChas(Period period, IReadOnlyCollection<ReportLine> redove)
    {
        var poChas = redove
            .GroupBy(red => ShopTime.HourOf(red.Moment))
            .ToDictionary(grupa => grupa.Key, grupa => grupa.ToList());

        var tochki = new List<ReportPoint>(24);

        for (var chas = 0; chas < 24; chas++)
        {
            tochki.Add(Tochka(
                period.Ot,
                period.Ot,
                chas,
                poChas.TryGetValue(chas, out var namereni) ? namereni : []));
        }

        return tochki;
    }

    private static ReportPoint Tochka(DateOnly ot, DateOnly doKoga, int? chas, List<ReportLine> redove) =>
        new(
            ot,
            doKoga,
            chas,
            redove.Sum(red => red.Broyki),
            redove.Sum(red => red.Chisto),
            redove.Select(red => red.OrderId).Distinct().Count());
}
