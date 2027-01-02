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

    /// <summary>
    /// Видовете ред за файла (задача „Анализи → От началото“, решение 4). Не
    /// следват графиката: файлът е за смятане, не за гледане, и цялата история
    /// по дни е нормално искане. Един ден е по час или по ден.
    /// </summary>
    public static IReadOnlyList<string> RazresheniZaFayl(int dni) =>
        dni <= 1
            ? [Chas, ReportGrouping.Den]
            : [ReportGrouping.Den, ReportGrouping.Sedmica, ReportGrouping.Mesec];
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
        IEnumerable<ReportLine> redove) =>
        Kofi(period, grupirane, redove, red => red.Moment, Tochka);

    /// <summary>
    /// Колко кофи (реда) ще има — без да се строят: прозорецът „Изтегляне“ казва
    /// броя за всеки вид ред, а 10 години по дни са 3660 точки. Същото правило
    /// като <see cref="Kofi{TRed, TTochka}"/>: по час винаги 24, непознатото е
    /// по ден, краищата се изрязват, но кофата пак е една.
    /// </summary>
    public static int KolkoKofi(Period period, string grupirane)
    {
        if (grupirane == ReportGroups.Chas)
        {
            return 24;
        }

        var vid = ReportGrouping.Poznato(grupirane) ? grupirane : ReportGrouping.Den;
        var parva = ReportPeriod.Kofa(period.Ot, vid);
        var posledna = ReportPeriod.Kofa(period.Do, vid);

        return vid switch
        {
            ReportGrouping.Sedmica => ((posledna.DayNumber - parva.DayNumber) / 7) + 1,
            ReportGrouping.Mesec => ((posledna.Year - parva.Year) * 12) + posledna.Month - parva.Month + 1,
            _ => period.Dni,
        };
    }

    /// <summary>
    /// Обхождането на кофите — едно за всички справки (задача „Анализи →
    /// Приходи“, 2.3). Всяка справка дава как се взима моментът на реда и как
    /// от редовете на една кофа става точка; празните кофи получават празен
    /// списък, краищата са изрязани до периода, а групирането по час е винаги
    /// 24 кофи.
    ///
    /// Ред с ден извън периода не влиза в нито една точка: изрязаната крайна
    /// седмица иначе би събрала и дните преди началото си, и сборът на точките
    /// вече не би бил числото на картата.
    /// </summary>
    /// <param name="tochka">Началото и краят на кофата, часът (само по час) и редовете в нея.</param>
    public static IReadOnlyList<TTochka> Kofi<TRed, TTochka>(
        Period period,
        string grupirane,
        IEnumerable<TRed> redove,
        Func<TRed, DateTimeOffset> moment,
        Func<DateOnly, DateOnly, int?, List<TRed>, TTochka> tochka)
    {
        var vsichki = redove
            .Where(red => ShopTime.DateOf(moment(red)) is var den && den >= period.Ot && den <= period.Do)
            .ToList();

        if (grupirane == ReportGroups.Chas)
        {
            return PoChas(period, vsichki, moment, tochka);
        }

        var vid = ReportGrouping.Poznato(grupirane) ? grupirane : ReportGrouping.Den;

        var poKofa = vsichki
            .Select(red => (Kofa: ReportPeriod.Kofa(ShopTime.DateOf(moment(red)), vid), Red: red))
            .GroupBy(par => par.Kofa)
            .ToDictionary(grupa => grupa.Key, grupa => grupa.Select(par => par.Red).ToList());

        var tochki = new List<TTochka>();
        var tekushta = ReportPeriod.Kofa(period.Ot, vid);
        var kray = ReportPeriod.Kofa(period.Do, vid);

        while (tekushta <= kray)
        {
            var sledvashta = ReportPeriod.Sledvashta(tekushta, vid);
            var nachalo = tekushta < period.Ot ? period.Ot : tekushta;
            var posleden = sledvashta.AddDays(-1);
            var krayNaKofata = posleden > period.Do ? period.Do : posleden;

            tochki.Add(tochka(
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
    private static List<TTochka> PoChas<TRed, TTochka>(
        Period period,
        IReadOnlyCollection<TRed> redove,
        Func<TRed, DateTimeOffset> moment,
        Func<DateOnly, DateOnly, int?, List<TRed>, TTochka> tochka)
    {
        var poChas = redove
            .GroupBy(red => ShopTime.HourOf(moment(red)))
            .ToDictionary(grupa => grupa.Key, grupa => grupa.ToList());

        var tochki = new List<TTochka>(24);

        for (var chas = 0; chas < 24; chas++)
        {
            tochki.Add(tochka(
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

/// <summary>Една поръчка, вече разделена (<see cref="RevenueSplit"/>), с момента си.</summary>
/// <param name="Moment">Кога е поръчката (UTC) — върнатата остава в деня на поръчката.</param>
public readonly record struct RevenueLine(DateTimeOffset Moment, RevenueSums Sumi);

/// <param name="Nachalo">Първият ден в кофата, изрязан до периода.</param>
/// <param name="Kray">Последният ден в кофата, изрязан до периода.</param>
/// <param name="Chas">Часът 0–23 по българско време; само при групиране по час.</param>
public readonly record struct RevenuePoint(DateOnly Nachalo, DateOnly Kray, int? Chas, RevenueSums Sumi);

/// <summary>
/// Точките на „Приходи“ (2.3): осемте числа за всеки час, ден, седмица или
/// месец, с нули в празните кофи. Кофите са общите на <see cref="ReportPoints"/>.
/// </summary>
public static class RevenuePoints
{
    public static IReadOnlyList<RevenuePoint> Postroy(
        Period period,
        string grupirane,
        IEnumerable<RevenueLine> porachki) =>
        ReportPoints.Kofi(
            period,
            grupirane,
            porachki,
            porachka => porachka.Moment,
            (ot, doKoga, chas, vKofata) => new RevenuePoint(
                ot,
                doKoga,
                chas,
                RevenueSums.Sbor(vKofata.Select(porachka => porachka.Sumi))));
}
