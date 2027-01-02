using System.Globalization;
using System.Text;

namespace Pero.Domain.Reports;

/// <summary>
/// Диалект на CSV писача (задача „Експорт/импорт“, решение 4 от обсъждането).
///
/// Един и същи файл „CSV“ се чете от два различни читателя с противоположни
/// очаквания. Excel на български локал иска точка и запетая, BOM и десетична
/// запетая — иначе показва една колона и развалена кирилица (мотивите са в
/// <see cref="CsvWriter"/>). WooCommerce, Magento и всеки друг машинен
/// консуматор искат стандартния RFC 4180: запетая, десетична точка, без BOM
/// изискване. Едно „правилно“ CSV няма; има диалект за читател.
///
/// Затова писачът е един, а решенията му са параметри: разделител, BOM,
/// десетичен знак и защитата от формули. Екранирането е общо — поле с
/// разделител, кавичка или нов ред се обгражда в кавички, кавичката вътре се
/// удвоява — защото него го искат и двата свята.
/// </summary>
public sealed class CsvDialect
{
    /// <summary>
    /// „За Excel (BG)“: `;`, BOM, десетична запетая, защита от формули.
    /// Поведението на отчетите от Етап 14 (Р168), непроменено.
    /// </summary>
    public static readonly CsvDialect ExcelBg = new(
        razdelitel: ';',
        sBom: true,
        desetichnaZapetaya: true,
        zashtitaOtFormuli: true,
        razshirenie: "csv",
        contentType: "text/csv; charset=utf-8");

    /// <summary>
    /// „Машинен“ (WooCommerce/стандарт): `,`, без BOM, десетична точка и БЕЗ
    /// защита от формули — апострофът, който пази Excel, за машината е чужд
    /// знак в данните и би развалил всяко SKU, започващо с тире.
    /// </summary>
    public static readonly CsvDialect Mashinen = new(
        razdelitel: ',',
        sBom: false,
        desetichnaZapetaya: false,
        zashtitaOtFormuli: false,
        razshirenie: "csv",
        contentType: "text/csv; charset=utf-8");

    /// <summary>
    /// TSV — предпочитаният файлов формат на Google Merchant. Табулация,
    /// десетична точка, без защита. Google казва: текст с табулация вътре се
    /// обгражда в кавички — тоест екранирането е същото като при CSV.
    /// </summary>
    public static readonly CsvDialect Tsv = new(
        razdelitel: '\t',
        sBom: false,
        desetichnaZapetaya: false,
        zashtitaOtFormuli: false,
        razshirenie: "tsv",
        contentType: "text/tab-separated-values; charset=utf-8");

    private CsvDialect(
        char razdelitel,
        bool sBom,
        bool desetichnaZapetaya,
        bool zashtitaOtFormuli,
        string razshirenie,
        string contentType)
    {
        Razdelitel = razdelitel;
        SBom = sBom;
        DesetichnaZapetaya = desetichnaZapetaya;
        ZashtitaOtFormuli = zashtitaOtFormuli;
        Razshirenie = razshirenie;
        ContentType = contentType;
    }

    public char Razdelitel { get; }

    /// <summary>Дали файлът започва с BOM — знакът, който казва на Excel „UTF-8 съм“.</summary>
    public bool SBom { get; }

    /// <summary>Десетичният знак на парите: запетая за човека, точка за машината.</summary>
    public bool DesetichnaZapetaya { get; }

    /// <summary>
    /// Дали водещ знак за формула се обезврежда с апостроф (CSV injection).
    /// Само за файловете, които ще се отварят в Excel.
    /// </summary>
    public bool ZashtitaOtFormuli { get; }

    /// <summary>Разширението на файла за сваляне: csv или tsv.</summary>
    public string Razshirenie { get; }

    /// <summary>MIME типът за отговора.</summary>
    public string ContentType { get; }

    /// <summary>Цял файл от заглавен ред и редове. Нов ред е CRLF, както в CsvWriter.</summary>
    public string Sglobi(IReadOnlyList<string> zaglavki, IEnumerable<IReadOnlyList<string>> redove)
    {
        var tekst = new StringBuilder(SBom ? CsvWriter.Bom : string.Empty);

        tekst.Append(Red(zaglavki));

        foreach (var red in redove)
        {
            tekst.Append(Red(red));
        }

        return tekst.ToString();
    }

    public string Red(IReadOnlyList<string> poleta) =>
        string.Join(Razdelitel, poleta.Select(Pole)) + "\r\n";

    /// <summary>Едно поле, екранирано по правилата на диалекта.</summary>
    public string Pole(string? stoynost)
    {
        var tekst = stoynost ?? string.Empty;

        if (ZashtitaOtFormuli && tekst.Length > 0 && (tekst[0] is '=' or '+' or '-' or '@') && !EOtricatelnoChislo(tekst))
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

    /// <summary>
    /// Голо отрицателно число („-6,40“, „-7“): Excel го чете като число, не като
    /// формула. Загубата в „Печалба“ е такова число — с апостроф файлът би дал
    /// текст вместо числото от екрана. Всичко друго след тирето се обезврежда.
    /// </summary>
    private static bool EOtricatelnoChislo(string tekst)
    {
        if (tekst.Length < 2 || tekst[0] != '-')
        {
            return false;
        }

        var imaZnak = false;

        for (var i = 1; i < tekst.Length; i++)
        {
            var znak = tekst[i];

            if (char.IsAsciiDigit(znak))
            {
                continue;
            }

            // Един десетичен знак, с цифри от двете страни.
            if (znak is ',' or '.' && !imaZnak && i > 1 && i < tekst.Length - 1)
            {
                imaZnak = true;
                continue;
            }

            return false;
        }

        return true;
    }

    /// <summary>Пари: две десетични, знакът — според диалекта, без знак за валута.</summary>
    public string Pari(decimal suma)
    {
        var tekst = suma.ToString("0.00", CultureInfo.InvariantCulture);

        return DesetichnaZapetaya ? tekst.Replace('.', ',') : tekst;
    }

    /// <summary>
    /// Число с десетична част само когато я има — за тегло в килограми и
    /// размери, където „0.015“ и „15“ са еднакво легитимни.
    /// </summary>
    public string Chislo(decimal stoynost)
    {
        var tekst = stoynost.ToString("0.###", CultureInfo.InvariantCulture);

        return DesetichnaZapetaya ? tekst.Replace('.', ',') : tekst;
    }

    /// <summary>Дата: ISO, за да се подрежда като текст и да се чете като дата.</summary>
    public string Data(DateOnly den) =>
        den.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public string Data(DateTimeOffset koga) =>
        koga.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
