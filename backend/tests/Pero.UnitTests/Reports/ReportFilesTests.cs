using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Общата таблица и трите писача на справките (задача „Анализи → Приходи“,
/// Етап 4): текстовете, изборът на колони, CSV и новият начин на Excel.
/// </summary>
public class ReportFilesTests
{
    private const string Nbsp = "\u00A0";

    // --- Текстовете като на екрана ----------------------------------------------

    [Theory]
    [InlineData(2682.10, "2682,10 €")]
    [InlineData(12682.1, "12" + Nbsp + "682,10 €")]
    [InlineData(1234567.891, "1" + Nbsp + "234" + Nbsp + "567,89 €")]
    [InlineData(0, "0,00 €")]
    [InlineData(-37.5, "-37,50 €")]
    public void Parite_sa_kato_na_ekrana(double suma, string ochakvano)
    {
        Assert.Equal(ochakvano, ReportText.Pari((decimal)suma));
    }

    [Theory]
    [InlineData(1234, "1234")]
    [InlineData(12345, "12" + Nbsp + "345")]
    [InlineData(0, "0")]
    public void Chislata_sa_kato_na_ekrana(int chislo, string ochakvano)
    {
        Assert.Equal(ochakvano, ReportText.Chislo(chislo));
    }

    [Theory]
    [InlineData("2026-12-01", "2026-12-30", "1–30 дек. 2026")]
    [InlineData("2026-12-21", "2026-12-27", "21–27 дек. 2026")]
    [InlineData("2026-10-26", "2026-11-01", "26 окт. – 1 ноем. 2026")]
    [InlineData("2026-12-28", "2027-01-03", "28 дек. 2026 – 3 ян. 2027")]
    [InlineData("2026-12-10", "2026-12-10", "10 дек. 2026")]
    public void Obhvatat_e_kato_obhvatVTekst(string ot, string doKoga, string ochakvano)
    {
        Assert.Equal(ochakvano, ReportText.Obhvat(DateOnly.Parse(ot), DateOnly.Parse(doKoga)));
    }

    [Theory]
    [InlineData("day", "2026-12-30", "2026-12-30", null, "30.12.2026")]
    [InlineData("week", "2026-12-21", "2026-12-27", null, "21–27 дек. 2026")]
    [InlineData("month", "2026-12-01", "2026-12-31", null, "декември 2026")]
    [InlineData("month", "2026-12-01", "2026-12-30", null, "1–30 дек. 2026")]
    [InlineData("month", "2026-02-01", "2026-02-28", null, "февруари 2026")]
    [InlineData("hour", "2026-12-10", "2026-12-10", 14, "14:00–15:00")]
    [InlineData("hour", "2026-12-10", "2026-12-10", 0, "00:00–01:00")]
    [InlineData("hour", "2026-12-10", "2026-12-10", 23, "23:00–24:00")]
    public void Kofata_v_parvata_kolona(string grupa, string nachalo, string kray, int? chas, string ochakvano)
    {
        Assert.Equal(ochakvano, ReportText.Kofa(grupa, DateOnly.Parse(nachalo), DateOnly.Parse(kray), chas));
    }

    [Theory]
    [InlineData("day", 1, "1 ден", "Дата")]
    [InlineData("day", 30, "30 дни", "Дата")]
    [InlineData("week", 1, "1 седмица", "Седмица")]
    [InlineData("week", 5, "5 седмици", "Седмица")]
    [InlineData("month", 1, "1 месец", "Месец")]
    [InlineData("month", 13, "13 месеца", "Месец")]
    [InlineData("hour", 24, "24 часа", "Час")]
    [InlineData("hour", 1, "1 час", "Час")]
    public void Edinstvenoto_chislo_i_zaglavieto(string grupa, int broy, string ochakvano, string zaglavie)
    {
        Assert.Equal(ochakvano, ReportText.BroyKofi(grupa, broy));
        Assert.Equal(zaglavie, ReportText.ZaglavieNaKofata(grupa));
    }

    // --- Изборът на колони ----------------------------------------------------------

    private static readonly ReportColumn<int, int>[] Koloni =
    [
        new("date", "Дата", ReportColumnKind.Date, _ => new DateOnly(2026, 12, 30), _ => "Общо: 1 ден"),
        new("orders", "Поръчки", ReportColumnKind.Integer, red => red, sbor => sbor),
        new("net", "Чисти", ReportColumnKind.Money, red => red * 1.5m, sbor => sbor * 1.5m),
        new("stock", "Наличност", ReportColumnKind.Integer, _ => "Не се следи", _ => string.Empty),
    ];

    [Fact]
    public void Bez_izbor_vlizat_vsichki()
    {
        Assert.Equal(4, ReportTables.Izberi(Koloni, null).Koloni.Count);
        Assert.Equal(4, ReportTables.Izberi(Koloni, []).Koloni.Count);
    }

    /// <summary>Първата е винаги вътре; редът е като на екрана, не като в заявката.</summary>
    [Fact]
    public void Izbranite_sa_v_reda_na_ekrana_i_parvata_e_vinagi_vatre()
    {
        var (izbrani, nepoznata) = ReportTables.Izberi(Koloni, ["stock", "orders"]);

        Assert.Null(nepoznata);
        Assert.Equal(["date", "orders", "stock"], izbrani.Select(kolona => kolona.Klyuch));
    }

    [Fact]
    public void Nepoznata_kolona_se_kazva()
    {
        Assert.Equal("price", ReportTables.Izberi(Koloni, ["net", "price"]).Nepoznat);
    }

    [Fact]
    public void Granicata_na_pdf_e_5000_reda()
    {
        Assert.True(ReportPdfLimit.Pozvolen(5000));
        Assert.False(ReportPdfLimit.Pozvolen(5001));
    }

    // --- CSV ----------------------------------------------------------------------------

    private static ReportTable Tablica() =>
        ReportTables.Sglobi("Приходи", "1–30 дек. 2026", [], "сбор", Koloni, [2, 3], 5);

    [Fact]
    public void Csv_denyat_e_iso_a_tekstat_v_chislova_kolona_ostava()
    {
        var redove = CsvWriter.Sglobi(Tablica()).TrimStart('\uFEFF').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(
            ["Дата;Поръчки;Чисти;Наличност", "2026-12-30;2;3,00;Не се следи", "2026-12-30;3;4,50;Не се следи", "Общо: 1 ден;5;7,50;"],
            redove);
    }

    // --- Excel: новият начин ---------------------------------------------------------

    private static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private static string Chast(byte[] baytove, string pat)
    {
        using var arhiv = new ZipArchive(new MemoryStream(baytove), ZipArchiveMode.Read);
        using var potok = arhiv.GetEntry(pat)!.Open();
        using var chetec = new StreamReader(potok, Encoding.UTF8);

        return chetec.ReadToEnd();
    }

    [Fact]
    public void Excel_parite_i_datata_sa_chisla_s_format()
    {
        var baytove = XlsxWriter.Sglobi(Tablica());
        var list = XDocument.Parse(Chast(baytove, "xl/worksheets/sheet1.xml"));
        var kletki = list.Descendants(S + "c").ToDictionary(kletka => (string)kletka.Attribute("r")!);

        // Датата е сериен номер с формата за дата; парите — числова клетка с формата за пари.
        Assert.Equal("46386", kletki["A2"].Element(S + "v")!.Value);
        Assert.Equal("3", (string?)kletki["A2"].Attribute("s"));
        Assert.Equal("3.0", kletki["C2"].Element(S + "v")!.Value);
        Assert.Equal("2", (string?)kletki["C2"].Attribute("s"));
        Assert.Equal("4", (string?)kletki["B2"].Attribute("s"));

        // Текст в числова колона е текст, не нула.
        Assert.Equal("inlineStr", (string?)kletki["D2"].Attribute("t"));

        // „Общо“ е удебелен: първата му клетка е текст с удебеления стил.
        Assert.Equal("Общо: 1 ден", kletki["A4"].Value);
        Assert.Equal("1", (string?)kletki["A4"].Attribute("s"));
        Assert.Equal("5", (string?)kletki["C4"].Attribute("s"));
        Assert.Equal(46386, XlsxWriter.SerienNomer(new DateOnly(2026, 12, 30)));
    }

    [Fact]
    public void Excel_redat_v_lista_i_v_stilovete_e_zadalzhitelen()
    {
        var baytove = XlsxWriter.Sglobi(Tablica());
        var list = XDocument.Parse(Chast(baytove, "xl/worksheets/sheet1.xml")).Root!;
        var stilove = XDocument.Parse(Chast(baytove, "xl/styles.xml")).Root!;

        Assert.Equal(["sheetViews", "cols", "sheetData"], list.Elements().Select(element => element.Name.LocalName));
        Assert.Equal(
            ["numFmts", "fonts", "fills", "borders", "cellStyleXfs", "cellXfs"],
            stilove.Elements().Select(element => element.Name.LocalName));

        // Замразеният заглавен ред.
        var pane = list.Descendants(S + "pane").Single();

        Assert.Equal(("1", "frozen", "A2"), ((string?)pane.Attribute("ySplit"), (string?)pane.Attribute("state"), (string?)pane.Attribute("topLeftCell")));

        // Форматът за пари с кавичките и първите два запазени fill.
        Assert.Contains("formatCode=\"#,##0.00 &quot;€&quot;\"", Chast(baytove, "xl/styles.xml"), StringComparison.Ordinal);
        Assert.Equal(
            ["none", "gray125"],
            stilove.Element(S + "fills")!.Elements().Select(fill => (string?)fill.Element(S + "patternFill")!.Attribute("patternType")));

        // Името на листа е справката.
        Assert.Contains("<sheet name=\"Приходи\"", Chast(baytove, "xl/workbook.xml"), StringComparison.Ordinal);

        // Ширините са според съдържанието: „Наличност“ / „Не се следи“ е по-широка от „Поръчки“.
        var shirini = list.Element(S + "cols")!.Elements().Select(kolona => double.Parse((string)kolona.Attribute("width")!, System.Globalization.CultureInfo.InvariantCulture)).ToList();

        Assert.True(shirini[3] > shirini[1]);
    }
}
