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

    /// <summary>
    /// Новият начин на викане (задача „Анализи → Приходи“, 4.4): общата
    /// таблица на справка, с вида на всяка колона. Старият `Sglobi` по-горе
    /// остава буква по буква същият — експортът на продукти го ползва.
    ///
    /// - Парите са числови клетки с формат `#,##0.00 "€"`, бройките — `#,##0`.
    /// - Денят е истинска дата (сериен номер от 30.12.1899) с формат
    ///   `dd.mm.yyyy`; седмица, месец и час са текст.
    /// - Текст в числова колона („Не се следи“, „Общо: 30 дни“) е текст.
    /// - Заглавният ред е удебелен и замразен, „Общо“ е удебелен, ширините са
    ///   според съдържанието, листът се казва като справката.
    /// </summary>
    public static byte[] Sglobi(ReportTable tablica)
    {
        using var pamet = new MemoryStream();

        using (var arhiv = new ZipArchive(pamet, ZipArchiveMode.Create, leaveOpen: true))
        {
            Zapis(arhiv, "[Content_Types].xml", ContentTypesXml);
            Zapis(arhiv, "_rels/.rels", RelsXml);
            Zapis(arhiv, "xl/workbook.xml", WorkbookXmlS(ImeNaLista(tablica.Zaglavie)));
            Zapis(arhiv, "xl/_rels/workbook.xml.rels", WorkbookRelsXml);
            Zapis(arhiv, "xl/styles.xml", StiloveSFormati);
            Zapis(arhiv, "xl/worksheets/sheet1.xml", ListSVidove(tablica));
        }

        return pamet.ToArray();
    }

    /// <summary>Денят като сериен номер на Excel: 30.12.2026 е 46386.</summary>
    public static int SerienNomer(DateOnly den) =>
        den.DayNumber - new DateOnly(1899, 12, 30).DayNumber;

    // Индексите в cellXfs на StiloveSFormati.
    private const int StilZaglavie = 1;
    private const int StilPari = 2;
    private const int StilData = 3;
    private const int StilCyalo = 4;
    private const int StilObshtoTekst = 1;
    private const int StilObshtoPari = 5;
    private const int StilObshtoCyalo = 6;
    private const int StilObshtoData = 7;

    private static string ListSVidove(ReportTable tablica)
    {
        var xml = new StringBuilder();
        var broyKoloni = tablica.Koloni.Count;

        xml.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        xml.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");

        // Редът е задължителен: sheetViews, cols, sheetData. Разменен ред прави
        // файла „повреден“ за Excel.
        xml.Append("<sheetViews><sheetView workbookViewId=\"0\">");
        xml.Append("<pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/>");
        xml.Append("<selection pane=\"bottomLeft\" activeCell=\"A2\" sqref=\"A2\"/>");
        xml.Append("</sheetView></sheetViews>");

        xml.Append("<cols>");

        for (var i = 0; i < broyKoloni; i++)
        {
            var shirina = Shirina(tablica, i);

            xml.Append("<col min=\"").Append(i + 1).Append("\" max=\"").Append(i + 1)
                .Append("\" width=\"").Append(shirina.ToString("0.##", CultureInfo.InvariantCulture))
                .Append("\" customWidth=\"1\"/>");
        }

        xml.Append("</cols>");
        xml.Append("<sheetData>");

        var nomer = 1;

        xml.Append("<row r=\"1\">");

        for (var i = 0; i < broyKoloni; i++)
        {
            TekstS(xml, Adres(i, nomer), tablica.Koloni[i].Zaglavie, StilZaglavie);
        }

        xml.Append("</row>");

        foreach (var red in tablica.Redove)
        {
            nomer++;
            Red(xml, tablica, red, nomer, obshto: false);
        }

        nomer++;
        Red(xml, tablica, tablica.Obshto, nomer, obshto: true);

        xml.Append("</sheetData>");
        xml.Append("</worksheet>");

        return xml.ToString();
    }

    private static void Red(StringBuilder xml, ReportTable tablica, IReadOnlyList<object?> red, int nomer, bool obshto)
    {
        xml.Append("<row r=\"").Append(nomer).Append("\">");

        for (var i = 0; i < tablica.Koloni.Count; i++)
        {
            var adres = Adres(i, nomer);
            var stoynost = i < red.Count ? red[i] : null;

            switch (stoynost)
            {
                case null:
                    break;

                case decimal pari:
                    ChisloS(xml, adres, pari.ToString(CultureInfo.InvariantCulture), obshto ? StilObshtoPari : StilPari);
                    break;

                case int chislo:
                    ChisloS(xml, adres, chislo.ToString(CultureInfo.InvariantCulture), obshto ? StilObshtoCyalo : StilCyalo);
                    break;

                case long chislo:
                    ChisloS(xml, adres, chislo.ToString(CultureInfo.InvariantCulture), obshto ? StilObshtoCyalo : StilCyalo);
                    break;

                case DateOnly den:
                    ChisloS(xml, adres, SerienNomer(den).ToString(CultureInfo.InvariantCulture), obshto ? StilObshtoData : StilData);
                    break;

                default:
                    TekstS(xml, adres, stoynost.ToString() ?? string.Empty, obshto ? StilObshtoTekst : 0);
                    break;
            }
        }

        xml.Append("</row>");
    }

    private static void ChisloS(StringBuilder xml, string adres, string chislo, int stil) =>
        xml.Append("<c r=\"").Append(adres).Append("\" s=\"").Append(stil).Append("\"><v>")
            .Append(chislo).Append("</v></c>");

    private static void TekstS(StringBuilder xml, string adres, string tekst, int stil)
    {
        xml.Append("<c r=\"").Append(adres).Append('"');

        if (stil != 0)
        {
            xml.Append(" s=\"").Append(stil).Append('"');
        }

        xml.Append(" t=\"inlineStr\"><is><t xml:space=\"preserve\">")
            .Append(Ekraniran(tekst))
            .Append("</t></is></c>");
    }

    /// <summary>„A1“, „B7“, „AA3“.</summary>
    private static string Adres(int kolona, int red)
    {
        var bukvi = string.Empty;
        var n = kolona + 1;

        while (n > 0)
        {
            var ostatak = (n - 1) % 26;

            bukvi = (char)('A' + ostatak) + bukvi;
            n = (n - 1) / 26;
        }

        return bukvi + red.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Ширината според най-дългия показан текст в колоната — заглавието,
    /// редовете и „Общо“ — между 8 и 60 знака.
    /// </summary>
    private static double Shirina(ReportTable tablica, int kolona)
    {
        var naiDalag = tablica.Koloni[kolona].Zaglavie.Length * 1.1;

        foreach (var red in tablica.Redove.Append(tablica.Obshto))
        {
            if (kolona >= red.Count)
            {
                continue;
            }

            var dalzhina = red[kolona] switch
            {
                null => 0,
                decimal pari => ReportText.Pari(pari).Length,
                int chislo => ReportText.Chislo(chislo).Length,
                long chislo => ReportText.Chislo(chislo).Length,
                DateOnly => 10,
                var drugo => (drugo.ToString() ?? string.Empty).Length,
            };

            naiDalag = Math.Max(naiDalag, dalzhina);
        }

        return Math.Clamp(Math.Ceiling(naiDalag) + 2, 8, 60);
    }

    /// <summary>
    /// Името на листа: до 31 знака и без `[ ] : * ? / \`, които Excel не
    /// приема; празното става „Справка“.
    /// </summary>
    private static string ImeNaLista(string zaglavie)
    {
        var chisto = new string(zaglavie.Where(znak => "[]:*?/\\".IndexOf(znak) < 0).ToArray()).Trim();

        if (chisto.Length == 0)
        {
            return "Справка";
        }

        return chisto.Length > 31 ? chisto[..31] : chisto;
    }

    private static string WorkbookXmlS(string imeNaLista) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" "
        + "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">"
        + "<sheets><sheet name=\"" + Ekraniran(imeNaLista).Replace("\"", "&quot;", StringComparison.Ordinal)
        + "\" sheetId=\"1\" r:id=\"rId1\"/></sheets>"
        + "</workbook>";

    // Редът в styles.xml е задължителен: numFmts, fonts, fills, borders,
    // cellStyleXfs, cellXfs. Първите два fill са запазени от Excel (none и
    // gray125). Кавичките във формата за пари са &quot;.
    //
    // cellXfs: 0 обикновен; 1 удебелен текст; 2 пари; 3 дата; 4 цяло число;
    // 5 удебелени пари; 6 удебелено цяло; 7 удебелена дата.
    private const string StiloveSFormati =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">"
        + "<numFmts count=\"2\">"
        + "<numFmt numFmtId=\"164\" formatCode=\"#,##0.00 &quot;€&quot;\"/>"
        + "<numFmt numFmtId=\"165\" formatCode=\"dd.mm.yyyy\"/>"
        + "</numFmts>"
        + "<fonts count=\"2\">"
        + "<font><sz val=\"11\"/><name val=\"Calibri\"/></font>"
        + "<font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font>"
        + "</fonts>"
        + "<fills count=\"2\">"
        + "<fill><patternFill patternType=\"none\"/></fill>"
        + "<fill><patternFill patternType=\"gray125\"/></fill>"
        + "</fills>"
        + "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>"
        + "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>"
        + "<cellXfs count=\"8\">"
        + "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>"
        + "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>"
        + "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>"
        + "<xf numFmtId=\"165\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>"
        + "<xf numFmtId=\"3\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>"
        + "<xf numFmtId=\"164\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\"/>"
        + "<xf numFmtId=\"3\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\"/>"
        + "<xf numFmtId=\"165\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\"/>"
        + "</cellXfs>"
        + "</styleSheet>";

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
