using System.Globalization;
using System.Text;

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
    public static string Sglobi(IReadOnlyList<string> zaglavki, IEnumerable<IReadOnlyList<string>> redove)
    {
        var tekst = new StringBuilder(Bom);

        tekst.Append(Red(zaglavki));

        foreach (var red in redove)
        {
            tekst.Append(Red(red));
        }

        return tekst.ToString();
    }

    public static string Red(IReadOnlyList<string> poleta) =>
        string.Join(Razdelitel, poleta.Select(Pole)) + "\r\n";

    /// <summary>
    /// Едно поле, екранирано.
    ///
    /// Водещият знак за равно, плюс, минус или @ се обезврежда с апостроф:
    /// Excel чете `=1+1` в клетка като ФОРМУЛА, а файл от чужд източник,
    /// който изпълнява формули, е дупка (CSV injection). Отчетът носи имена на
    /// продукти и бележки от клиенти — текст, писан отвън.
    /// </summary>
    public static string Pole(string? stoynost)
    {
        var tekst = stoynost ?? string.Empty;

        if (tekst.Length > 0 && (tekst[0] is '=' or '+' or '-' or '@'))
        {
            tekst = "'" + tekst;
        }

        var iskaKavichki = tekst.Contains(Razdelitel)
            || tekst.Contains('"')
            || tekst.Contains('\n')
            || tekst.Contains('\r');

        return iskaKavichki
            ? '"' + tekst.Replace("\"", "\"\"", StringComparison.Ordinal) + '"'
            : tekst;
    }

    /// <summary>Пари за Excel: две десетични с ЗАПЕТАЯ, без знак за валута.</summary>
    public static string Pari(decimal suma) =>
        suma.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');

    /// <summary>Дата за Excel: ISO, за да се подрежда като текст и да се чете като дата.</summary>
    public static string Data(DateOnly den) =>
        den.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Data(DateTimeOffset koga) =>
        koga.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
