using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Pero.Domain.Reports;

/// <summary>
/// Минимален XLSX писач — една таблица, един лист (задача „Експорт/импорт“).
///
/// Ръчен, а не библиотека, по сметка: .xlsx е ZIP с шепа XML файлове, а
/// нуждата ни е „заглавен ред + редове с текст и числа“. ClosedXML или EPPlus
/// биха донесли мегабайти зависимости (и лицензни въпроси) за десет реда XML.
/// `System.IO.Compression` е в самия .NET.
///
/// Решенията:
/// **Текстът е inline** (`t="inlineStr"`), не през sharedStrings — една част
/// по-малко и никакво броене на индекси; за файл до десетки хиляди редове
/// разликата в размера е без значение.
/// **Числата са числови клетки** — целта на XLSX пред CSV е именно числата да
/// се сумират без диалози за формат.
/// **Без стилове и формули** — експортът е данни; който иска да ги оцвети,
/// го прави в Excel.
/// </summary>
public static class XlsxWriter
{
    public const string ContentType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public const string Razshirenie = "xlsx";

    /// <summary>
    /// Цял файл: заглавен ред и редове. Стойност `null` е празна клетка;
    /// `decimal`, `int`, `long` и `double` стават числови клетки; всичко
    /// останало — текст (датите се подават вече форматирани, ISO, от писача
    /// на реда — както в CSV диалектите).
    /// </summary>
    public static byte[] Sglobi(IReadOnlyList<string> zaglavki, IEnumerable<IReadOnlyList<object?>> redove)
    {
        using var pamet = new MemoryStream();

        // leaveOpen, за да може ToArray СЛЕД като архивът е затворен и е
        // дописал централната си директория — иначе файлът е отрязан ZIP.
        using (var arhiv = new ZipArchive(pamet, ZipArchiveMode.Create, leaveOpen: true))
        {
            Zapis(arhiv, "[Content_Types].xml", ContentTypesXml);
            Zapis(arhiv, "_rels/.rels", RelsXml);
            Zapis(arhiv, "xl/workbook.xml", WorkbookXml);
            Zapis(arhiv, "xl/_rels/workbook.xml.rels", WorkbookRelsXml);
            Zapis(arhiv, "xl/styles.xml", StylesXml);
            Zapis(arhiv, "xl/worksheets/sheet1.xml", SheetXml(zaglavki, redove));
        }

        return pamet.ToArray();
    }

    private static void Zapis(ZipArchive arhiv, string pat, string sadarzhanie)
    {
        var zapis = arhiv.CreateEntry(pat, CompressionLevel.Optimal);

        using var potok = zapis.Open();
        using var pisach = new StreamWriter(potok, new UTF8Encoding(false));

        pisach.Write(sadarzhanie);
    }

    private static string SheetXml(
        IReadOnlyList<string> zaglavki,
        IEnumerable<IReadOnlyList<object?>> redove)
    {
        var xml = new StringBuilder();

        xml.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        xml.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
        xml.Append("<sheetData>");

        xml.Append("<row>");

        foreach (var zaglavka in zaglavki)
        {
            Tekst(xml, zaglavka);
        }

        xml.Append("</row>");

        foreach (var red in redove)
        {
            xml.Append("<row>");

            foreach (var stoynost in red)
            {
                Kletka(xml, stoynost);
            }

            xml.Append("</row>");
        }

        xml.Append("</sheetData>");
        xml.Append("</worksheet>");

        return xml.ToString();
    }

    private static void Kletka(StringBuilder xml, object? stoynost)
    {
        switch (stoynost)
        {
            case null:
                // Празната клетка пак се пише, за да не се изместят колоните:
                // в sheetData без адреси на клетките мястото Е подредбата.
                xml.Append("<c t=\"inlineStr\"><is><t/></is></c>");
                break;

            case decimal chislo:
                Chislo(xml, chislo.ToString(CultureInfo.InvariantCulture));
                break;

            case int chislo:
                Chislo(xml, chislo.ToString(CultureInfo.InvariantCulture));
                break;

            case long chislo:
                Chislo(xml, chislo.ToString(CultureInfo.InvariantCulture));
                break;

            case double chislo:
                Chislo(xml, chislo.ToString(CultureInfo.InvariantCulture));
                break;

            default:
                Tekst(xml, stoynost.ToString() ?? string.Empty);
                break;
        }
    }

    private static void Chislo(StringBuilder xml, string chislo) =>
        xml.Append("<c><v>").Append(chislo).Append("</v></c>");

    private static void Tekst(StringBuilder xml, string tekst)
    {
        // xml:space="preserve" пази водещи и крайни интервали и новите
        // редове — описание с абзаци трябва да излезе от Excel същото.
        xml.Append("<c t=\"inlineStr\"><is><t xml:space=\"preserve\">")
            .Append(Ekraniran(tekst))
            .Append("</t></is></c>");
    }

    /// <summary>
    /// XML екраниране плюс чистене на управляващите знаци: XML 1.0 просто
    /// няма как да носи знак под U+0020 освен табулация и новите редове, а
    /// едно такова в описание прави целия файл неотваряем.
    /// </summary>
    private static string Ekraniran(string tekst)
    {
        var chist = new StringBuilder(tekst.Length);

        foreach (var znak in tekst)
        {
            switch (znak)
            {
                case '&':
                    chist.Append("&amp;");
                    break;
                case '<':
                    chist.Append("&lt;");
                    break;
                case '>':
                    chist.Append("&gt;");
                    break;
                case '\t' or '\n' or '\r':
                    chist.Append(znak);
                    break;
                default:
                    if (znak >= ' ')
                    {
                        chist.Append(znak);
                    }

                    break;
            }
        }

        return chist.ToString();
    }

    private const string ContentTypesXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
        + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
        + "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
        + "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>"
        + "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"
        + "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>"
        + "</Types>";

    private const string RelsXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
        + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>"
        + "</Relationships>";

    // Името на листа е „Продукти“: файлът е продуктов експорт, а име по
    // подразбиране като Sheet1 е първото, което човек преименува.
    private const string WorkbookXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" "
        + "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">"
        + "<sheets><sheet name=\"Продукти\" sheetId=\"1\" r:id=\"rId1\"/></sheets>"
        + "</workbook>";

    private const string WorkbookRelsXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
        + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>"
        + "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>"
        + "</Relationships>";

    // Най-малкият styles.xml, който Excel приема: по един запис от всяко
    // задължително семейство. Без него някои четци отказват целия файл.
    private const string StylesXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">"
        + "<fonts count=\"1\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>"
        + "<fills count=\"1\"><fill><patternFill patternType=\"none\"/></fill></fills>"
        + "<borders count=\"1\"><border/></borders>"
        + "<cellStyleXfs count=\"1\"><xf/></cellStyleXfs>"
        + "<cellXfs count=\"1\"><xf xfId=\"0\"/></cellXfs>"
        + "</styleSheet>";
}
