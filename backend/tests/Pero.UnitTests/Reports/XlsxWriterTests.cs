using System.IO.Compression;
using System.Text;
using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Минималният XLSX писач. Файлът се проверява, както би го проверил четец:
/// разархивира се и се четат частите — не се сравнява байт по байт, защото
/// компресията не е част от договора.
/// </summary>
public class XlsxWriterTests
{
    [Fact]
    public void Faylat_e_ZIP_sas_zadalzhitelnite_chasti()
    {
        var baytove = XlsxWriter.Sglobi(["A"], [["1"]]);

        // PK — подписът на ZIP.
        Assert.Equal(0x50, baytove[0]);
        Assert.Equal(0x4B, baytove[1]);

        using var arhiv = new ZipArchive(new MemoryStream(baytove), ZipArchiveMode.Read);

        Assert.NotNull(arhiv.GetEntry("[Content_Types].xml"));
        Assert.NotNull(arhiv.GetEntry("_rels/.rels"));
        Assert.NotNull(arhiv.GetEntry("xl/workbook.xml"));
        Assert.NotNull(arhiv.GetEntry("xl/_rels/workbook.xml.rels"));
        Assert.NotNull(arhiv.GetEntry("xl/styles.xml"));
        Assert.NotNull(arhiv.GetEntry("xl/worksheets/sheet1.xml"));
    }

    [Fact]
    public void Tekstat_e_inline_a_chislata_sa_chislovi_kletki()
    {
        var list = List(XlsxWriter.Sglobi(
            ["Име", "Цена"],
            [["Писалка Атлас", 10.50m]]));

        Assert.Contains("<t xml:space=\"preserve\">Писалка Атлас</t>", list, StringComparison.Ordinal);
        Assert.Contains("<c><v>10.50</v></c>", list, StringComparison.Ordinal);
    }

    [Fact]
    public void Kirilicata_i_specialnite_znaci_se_ekranirat()
    {
        var list = List(XlsxWriter.Sglobi(["Колона"], [["<b>А&Б</b>"]]));

        Assert.Contains("&lt;b&gt;А&amp;Б&lt;/b&gt;", list, StringComparison.Ordinal);
    }

    [Fact]
    public void Prazna_kletka_pazi_myastoto_na_kolonata()
    {
        var list = List(XlsxWriter.Sglobi(["A", "B", "C"], [[null, "x", null]]));

        // Трите клетки на реда ги има, с празните включително — иначе „x“
        // би се преместил в първата колона. Шест общо: три заглавни и три данни.
        Assert.Contains("<is><t/></is>", list, StringComparison.Ordinal);
        Assert.Equal(6, Broy(list, "<c "));
    }

    [Fact]
    public void Upravlyavasht_znak_ne_chupi_fayla()
    {
        var list = List(XlsxWriter.Sglobi(["A"], [["зле\u0001зле"]]));

        Assert.Contains("злезле", list, StringComparison.Ordinal);
    }

    [Fact]
    public void Noviyat_red_v_kletka_ostava()
    {
        var list = List(XlsxWriter.Sglobi(["A"], [["първи\nвтори"]]));

        Assert.Contains("първи\nвтори", list, StringComparison.Ordinal);
    }

    private static string List(byte[] baytove)
    {
        using var arhiv = new ZipArchive(new MemoryStream(baytove), ZipArchiveMode.Read);
        using var potok = arhiv.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        using var chetec = new StreamReader(potok, Encoding.UTF8);

        return chetec.ReadToEnd();
    }

    private static int Broy(string tekst, string tarsen)
    {
        var broy = 0;
        var ot = 0;

        while ((ot = tekst.IndexOf(tarsen, ot, StringComparison.Ordinal)) >= 0)
        {
            broy++;
            ot += tarsen.Length;
        }

        return broy;
    }
}
