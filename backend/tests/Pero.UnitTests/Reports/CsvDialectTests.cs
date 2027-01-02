using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Трите диалекта на един и същи писач (задача „Експорт/импорт“). Предметът е
/// разликата: едни и същи данни, три различни файла — и само Excel диалектът
/// пази старото поведение на отчетите.
/// </summary>
public class CsvDialectTests
{
    // --- Excel-BG: старото поведение, дума по дума -------------------------

    [Fact]
    public void ExcelBg_e_staroto_povedenie_na_CsvWriter()
    {
        var ochakvano = CsvWriter.Sglobi(["Продукт", "Цена"], [["Писалка; делукс", "10,50"]]);
        var realno = CsvDialect.ExcelBg.Sglobi(["Продукт", "Цена"], [["Писалка; делукс", "10,50"]]);

        Assert.Equal(ochakvano, realno);
    }

    [Fact]
    public void ExcelBg_ima_BOM_tochka_i_zapetaya_i_desetichna_zapetaya()
    {
        var csv = CsvDialect.ExcelBg.Sglobi(["A", "B"], [["1", "2"]]);

        Assert.StartsWith(CsvWriter.Bom, csv, StringComparison.Ordinal);
        Assert.Contains("A;B\r\n", csv, StringComparison.Ordinal);
        Assert.Equal("10,50", CsvDialect.ExcelBg.Pari(10.5m));
    }

    [Fact]
    public void ExcelBg_obezvrezhda_formulite()
    {
        Assert.StartsWith("'", CsvDialect.ExcelBg.Pole("=1+1"), StringComparison.Ordinal);
    }

    /// <summary>
    /// Печалбата може да е загуба (задача „Доставка с карта, данъци и печалба“,
    /// Етап 8). Голо число не е формула: апострофът би го направил текст и
    /// файлът вече не би дал числото от екрана. Тире с нещо след числото
    /// остава обезвредено.
    /// </summary>
    [Theory]
    [InlineData("-6,40")]
    [InlineData("-109,19")]
    [InlineData("-1234567,89")]
    [InlineData("-7")]
    public void ExcelBg_ne_pipa_otricatelno_chislo(string chislo)
    {
        Assert.Equal(chislo, CsvDialect.ExcelBg.Pole(chislo));
        Assert.Equal(chislo, CsvWriter.Pole(chislo));
    }

    [Theory]
    [InlineData("-6,40+1")]
    [InlineData("-")]
    [InlineData("-6,40 €")]
    [InlineData("-1,2,3")]
    [InlineData("-6,40\n")]
    public void ExcelBg_obezvrezhda_tire_s_drugo_sled_chisloto(string opasno)
    {
        Assert.StartsWith("'", CsvDialect.ExcelBg.Pole(opasno).TrimStart('"'), StringComparison.Ordinal);
    }

    [Fact]
    public void Fayl_s_otricatelna_pechalba_e_chislo()
    {
        Assert.Equal("-6,40", CsvDialect.ExcelBg.Pole(CsvDialect.ExcelBg.Pari(-6.4m)));
    }

    // --- Машинният: стандартът ---------------------------------------------

    [Fact]
    public void Mashinniyat_e_bez_BOM_sas_zapetaya_i_tochka()
    {
        var csv = CsvDialect.Mashinen.Sglobi(["A", "B"], [["1", "2"]]);

        Assert.False(csv.StartsWith(CsvWriter.Bom, StringComparison.Ordinal));
        Assert.StartsWith("A,B\r\n", csv, StringComparison.Ordinal);
        Assert.Equal("10.50", CsvDialect.Mashinen.Pari(10.5m));
    }

    /// <summary>
    /// БЕЗ защита от формули: апострофът би развалил всяко SKU, започващо с
    /// тире — машината не изпълнява формули, а чете данни.
    /// </summary>
    [Fact]
    public void Mashinniyat_ne_pipa_vodeshtiya_znak()
    {
        Assert.Equal("-SKU-1", CsvDialect.Mashinen.Pole("-SKU-1"));
        Assert.Equal("=A1", CsvDialect.Mashinen.Pole("=A1"));
    }

    [Fact]
    public void Mashinniyat_ekranira_zapetayata_a_ne_tochkata_i_zapetayata()
    {
        Assert.Equal("\"edno,dve\"", CsvDialect.Mashinen.Pole("edno,dve"));
        Assert.Equal("edno;dve", CsvDialect.Mashinen.Pole("edno;dve"));
    }

    // --- TSV ----------------------------------------------------------------

    [Fact]
    public void Tsv_deli_s_tabulaciya()
    {
        var red = CsvDialect.Tsv.Red(["edno", "dve"]);

        Assert.Equal("edno\tdve\r\n", red);
    }

    /// <summary>Текст с табулация вътре се обгражда — правилото на Google за TSV.</summary>
    [Fact]
    public void Tsv_ekranira_tabulaciyata_v_pole()
    {
        Assert.Equal("\"edno\tdve\"", CsvDialect.Tsv.Pole("edno\tdve"));
    }

    // --- Общото --------------------------------------------------------------

    [Theory]
    [InlineData("kazva \"da\"", "\"kazva \"\"da\"\"\"")]
    public void Kavichkata_se_udvoyava_navsyakade(string stoynost, string ochakvano)
    {
        Assert.Equal(ochakvano, CsvDialect.ExcelBg.Pole(stoynost));
        Assert.Equal(ochakvano, CsvDialect.Mashinen.Pole(stoynost));
        Assert.Equal(ochakvano, CsvDialect.Tsv.Pole(stoynost));
    }

    [Fact]
    public void Pole_s_nov_red_se_obgrazhda_navsyakade()
    {
        foreach (var dialekt in new[] { CsvDialect.ExcelBg, CsvDialect.Mashinen, CsvDialect.Tsv })
        {
            Assert.StartsWith("\"", dialekt.Pole("red\nvtori"), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Chisloto_nosi_samo_nuzhnite_desetichni()
    {
        Assert.Equal("0.015", CsvDialect.Mashinen.Chislo(0.015m));
        Assert.Equal("15", CsvDialect.Mashinen.Chislo(15m));
        Assert.Equal("0,015", CsvDialect.ExcelBg.Chislo(0.015m));
    }

    [Fact]
    public void Datite_sa_ISO_i_v_trite_dialekta()
    {
        var den = new DateOnly(2026, 12, 29);

        Assert.Equal("2026-12-29", CsvDialect.ExcelBg.Data(den));
        Assert.Equal("2026-12-29", CsvDialect.Mashinen.Data(den));
        Assert.Equal("2026-12-29", CsvDialect.Tsv.Data(den));
    }

    [Fact]
    public void Razshireniyata_i_tipovete_sa_na_dialekta()
    {
        Assert.Equal("csv", CsvDialect.ExcelBg.Razshirenie);
        Assert.Equal("csv", CsvDialect.Mashinen.Razshirenie);
        Assert.Equal("tsv", CsvDialect.Tsv.Razshirenie);
        Assert.Contains("tab-separated", CsvDialect.Tsv.ContentType, StringComparison.Ordinal);
    }
}
