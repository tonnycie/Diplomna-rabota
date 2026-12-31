namespace Pero.Domain.Reports;

/// <summary>
/// Видът на колона във файл: определя клетката в Excel, текста в CSV и
/// подравняването в PDF. Стойността може да е и текст в числова колона
/// („Не се следи“, „Общо: 30 дни“) — тогава клетката е текст, а не нула.
/// </summary>
public enum ReportColumnKind
{
    Text,
    Integer,
    Money,
    Date,
}

/// <summary>
/// Описанието на една колона на справка — на ЕДНО място (задача „Анализи →
/// Приходи“, 4.1): ключ, заглавие във файла, вид, стойност за ред и стойност
/// за реда „Общо“. Сборовете идват от сървърната справка, не се събират тук.
/// </summary>
/// <param name="Stoynost">`decimal` (пари), `int` (бройки), `DateOnly` (ден), `string` или `null`.</param>
/// <param name="Obshto">Клетката в реда „Общо“.</param>
public sealed record ReportColumn<TRed, TObshto>(
    string Klyuch,
    string Zaglavie,
    ReportColumnKind Vid,
    Func<TRed, object?> Stoynost,
    Func<TObshto, object?> Obshto);

/// <summary>Колона в готовата таблица: без стойностите, те са в редовете.</summary>
public sealed record ReportTableColumn(string Klyuch, string Zaglavie, ReportColumnKind Vid);

/// <summary>
/// Общата таблица на файл: трите писача (Excel, CSV, PDF) получават само нея
/// и не знаят коя е справката.
/// </summary>
/// <param name="Zaglavie">„Приходи“, „Продукти“ — и името на листа в Excel.</param>
/// <param name="Period">„1–30 дек. 2026“.</param>
/// <param name="Belezhki">Редове под периода в PDF: филтърът („Търсене: „Lamy““).</param>
/// <param name="Sbor">Редът с общите числа в PDF — същият като сборния ред на екрана.</param>
public sealed record ReportTable(
    string Zaglavie,
    string Period,
    IReadOnlyList<string> Belezhki,
    string Sbor,
    IReadOnlyList<ReportTableColumn> Koloni,
    IReadOnlyList<IReadOnlyList<object?>> Redove,
    IReadOnlyList<object?> Obshto);

/// <summary>Изборът на колони за файла и сглобяването на таблицата.</summary>
public static class ReportTables
{
    /// <summary>
    /// Избраните колони в реда НА ЕКРАНА, не на заявката. Първата (дата или
    /// заглавие) е винаги вътре, и да не е поискана: без нея редът нищо не
    /// значи. Без избор (`null` или празно) влизат всички. Непознат ключ е
    /// отказ — връща се самият ключ, за да го каже съобщението.
    /// </summary>
    public static (IReadOnlyList<ReportColumn<TRed, TObshto>> Koloni, string? Nepoznat) Izberi<TRed, TObshto>(
        IReadOnlyList<ReportColumn<TRed, TObshto>> vsichki,
        IReadOnlyList<string>? poiskani)
    {
        if (poiskani is null || poiskani.Count == 0)
        {
            return (vsichki, null);
        }

        var poznati = vsichki.Select(kolona => kolona.Klyuch).ToHashSet(StringComparer.Ordinal);
        var nepoznat = poiskani.FirstOrDefault(klyuch => !poznati.Contains(klyuch));

        if (nepoznat is not null)
        {
            return ([], nepoznat);
        }

        var izbrani = poiskani.ToHashSet(StringComparer.Ordinal);

        return (vsichki.Where((kolona, index) => index == 0 || izbrani.Contains(kolona.Klyuch)).ToList(), null);
    }

    public static ReportTable Sglobi<TRed, TObshto>(
        string zaglavie,
        string period,
        IReadOnlyList<string> belezhki,
        string sbor,
        IReadOnlyList<ReportColumn<TRed, TObshto>> koloni,
        IEnumerable<TRed> redove,
        TObshto obshto) =>
        new(
            zaglavie,
            period,
            belezhki,
            sbor,
            koloni.Select(kolona => new ReportTableColumn(kolona.Klyuch, kolona.Zaglavie, kolona.Vid)).ToList(),
            redove
                .Select(red => (IReadOnlyList<object?>)koloni.Select(kolona => kolona.Stoynost(red)).ToList())
                .ToList(),
            koloni.Select(kolona => kolona.Obshto(obshto)).ToList());
}

/// <summary>
/// Границата на PDF (4.2): над 5000 реда документът е десетки страници и се
/// прави бавно — тогава прозорецът предлага Excel. Чиста функция, за да се
/// изпита без хиляди записи в базата.
/// </summary>
public static class ReportPdfLimit
{
    public const int MaksRedove = 5000;

    public static bool Pozvolen(int redove) => redove <= MaksRedove;
}
