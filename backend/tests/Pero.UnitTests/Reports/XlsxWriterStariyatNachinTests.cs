using System.IO.Compression;
using System.Text;
using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Старият начин на викане на `XlsxWriter.Sglobi` — този на експорта на
/// продукти — остава буква по буква същият (задача „Анализи → Приходи“, 4.4).
/// Частите са записани от писача ПРЕДИ задачата и се сравняват като текст:
/// байтовете на ZIP не са договор, защото в него има час.
/// </summary>
public class XlsxWriterStariyatNachinTests
{
    private const string Glava = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>";

    private static readonly Dictionary<string, string> Ochakvani = new()
    {
        ["[Content_Types].xml"] = Glava
            + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
            + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
            + "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
            + "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>"
            + "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"
            + "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>"
            + "</Types>",
        ["_rels/.rels"] = Glava
            + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
            + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>"
            + "</Relationships>",
        ["xl/workbook.xml"] = Glava
            + "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" "
            + "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">"
            + "<sheets><sheet name=\"Продукти\" sheetId=\"1\" r:id=\"rId1\"/></sheets>"
            + "</workbook>",
        ["xl/_rels/workbook.xml.rels"] = Glava
            + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
            + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>"
            + "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>"
            + "</Relationships>",
        ["xl/styles.xml"] = Glava
            + "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">"
            + "<fonts count=\"1\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>"
            + "<fills count=\"1\"><fill><patternFill patternType=\"none\"/></fill></fills>"
            + "<borders count=\"1\"><border/></borders>"
            + "<cellStyleXfs count=\"1\"><xf/></cellStyleXfs>"
            + "<cellXfs count=\"1\"><xf xfId=\"0\"/></cellXfs>"
            + "</styleSheet>",
        ["xl/worksheets/sheet1.xml"] = Glava
            + "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">"
            + "<sheetData>"
            + "<row><c t=\"inlineStr\"><is><t xml:space=\"preserve\">Име</t></is></c><c t=\"inlineStr\"><is><t xml:space=\"preserve\">Цена</t></is></c><c t=\"inlineStr\"><is><t xml:space=\"preserve\">Бройки</t></is></c><c t=\"inlineStr\"><is><t xml:space=\"preserve\">Дата</t></is></c></row>"
            + "<row><c t=\"inlineStr\"><is><t xml:space=\"preserve\">Писалка &lt;Атлас&gt; &amp; Ко</t></is></c><c><v>10.50</v></c><c><v>3</v></c><c t=\"inlineStr\"><is><t xml:space=\"preserve\">2026-12-30</t></is></c></row>"
            + "<row><c t=\"inlineStr\"><is><t/></is></c><c><v>7</v></c><c><v>1.5</v></c><c t=\"inlineStr\"><is><t xml:space=\"preserve\">ред\nвтори</t></is></c></row>"
            + "</sheetData>"
            + "</worksheet>",
    };

    [Fact]
    public void Chastite_sa_kakto_predi_zadachata()
    {
        var baytove = XlsxWriter.Sglobi(
            ["Име", "Цена", "Бройки", "Дата"],
            [
                ["Писалка <Атлас> & Ко", 10.50m, 3, "2026-12-30"],
                [null, 7L, 1.5d, "ред\nвтори"],
            ]);

        using var arhiv = new ZipArchive(new MemoryStream(baytove), ZipArchiveMode.Read);

        Assert.Equal(
            Ochakvani.Keys.Order(StringComparer.Ordinal),
            arhiv.Entries.Select(chast => chast.FullName).Order(StringComparer.Ordinal));

        foreach (var (pat, sadarzhanie) in Ochakvani)
        {
            using var potok = arhiv.GetEntry(pat)!.Open();
            using var chetec = new StreamReader(potok, Encoding.UTF8);

            Assert.Equal(sadarzhanie, chetec.ReadToEnd());
        }
    }
}
