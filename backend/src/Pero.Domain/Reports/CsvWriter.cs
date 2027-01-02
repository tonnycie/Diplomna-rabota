using System.Globalization;

namespace Pero.Domain.Reports;

/// <summary>
/// CSV за Excel на българска машина (Етап 14, Р168).
///
/// Три решения, всяко от които е грешка в очите на стандарта и правилно в
/// очите на читателя:
///
/// **Разделителят е ТОЧКА И ЗАПЕТАЯ, не запетая.** Excel на локал с десетична
/// запетая чете файл със запетаи като ЕДНА колона. RFC 4180 казва запетая;
/// файлът, който отваря една колона, не е отчет.
///
/// **Отпред стои BOM.** Без него Excel чете UTF-8 като ANSI и кирилицата
/// излиза развалена — най-честият въпрос към всяка счетоводна интеграция.
///
/// **Десетичният знак е ЗАПЕТАЯ.** Същата причина: „38.59“ в клетка на
/// български Excel е текст, не число, и не се сумира.
///
/// Екранирането следва стандарта: поле с разделител, кавичка или нов ред се
/// обгражда в кавички, а кавичката вътре се удвоява.
///
/// От задачата „Експорт/импорт“ решенията са параметри на
/// <see cref="CsvDialect"/> и този клас е името на диалекта „за Excel“:
/// старите повиквания и тестове остават верни дума по дума, а машинният CSV
/// и TSV са другите две му лица.
/// </summary>
public static class CsvWriter
{
    public const char Razdelitel = ';';

    /// <summary>Знакът, който казва на Excel, че файлът е UTF-8.</summary>
    public const string Bom = "\uFEFF";

    /// <summary>
    /// Цял файл от заглавен ред и редове.
    ///
    /// Нов ред е CRLF: стандартът го иска и старите четци на Windows го
    /// очакват.
    /// </summary>
    public static string Sglobi(IReadOnlyList<string> zaglavki, IEnumerable<IReadOnlyList<string>> redove) =>
        CsvDialect.ExcelBg.Sglobi(zaglavki, redove);

    public static string Red(IReadOnlyList<string> poleta) =>
        CsvDialect.ExcelBg.Red(poleta);

    /// <summary>
    /// Общата таблица на справка (задача „Анализи → Приходи“, 4.3): заглавният
    /// ред, редовете и „Общо“. Денят е ISO (`2026-12-30`) — нарочно, за да се
    /// подрежда и като текст, а Excel го чете като дата; седмица, месец и час
    /// са вече текст, същият като на екрана.
    /// </summary>
    public static string Sglobi(ReportTable tablica) =>
        Sglobi(
            tablica.Koloni.Select(kolona => kolona.Zaglavie).ToList(),
            tablica.Redove.Append(tablica.Obshto).Select(red => (IReadOnlyList<string>)red.Select(Kletka).ToList()));

    private static string Kletka(object? stoynost) => stoynost switch
    {
        null => string.Empty,
        decimal pari => Pari(pari),
        int chislo => chislo.ToString(CultureInfo.InvariantCulture),
        long chislo => chislo.ToString(CultureInfo.InvariantCulture),
        DateOnly den => Data(den),
        _ => stoynost.ToString() ?? string.Empty,
    };

    /// <summary>
    /// Едно поле, екранирано.
    ///
    /// Водещият знак за равно, плюс, минус или @ се обезврежда с апостроф:
    /// Excel чете `=1+1` в клетка като ФОРМУЛА, а файл от чужд източник,
    /// който изпълнява формули, е дупка (CSV injection). Отчетът носи имена на
    /// продукти и бележки от клиенти — текст, писан отвън.
    /// </summary>
    public static string Pole(string? stoynost) =>
        CsvDialect.ExcelBg.Pole(stoynost);

    /// <summary>Пари за Excel: две десетични с ЗАПЕТАЯ, без знак за валута.</summary>
    public static string Pari(decimal suma) =>
        CsvDialect.ExcelBg.Pari(suma);

    /// <summary>Дата за Excel: ISO, за да се подрежда като текст и да се чете като дата.</summary>
    public static string Data(DateOnly den) =>
        den.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Data(DateTimeOffset koga) =>
        koga.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
