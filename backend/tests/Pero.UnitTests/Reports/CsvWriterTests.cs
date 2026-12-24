using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// CSV за Excel на българска машина (Р168).
///
/// Предметът са трите решения, които противоречат на стандарта и обслужват
/// читателя: точка и запетая за разделител, BOM отпред и запетая за десетичен
/// знак. Плюс едно, което обслужва сигурността: водещият знак за равно се
/// обезврежда.
/// </summary>
public class CsvWriterTests
{
    // --- Форматът ---------------------------------------------------------------

    [Fact]
    public void Faylat_zapochva_s_BOM()
    {
        var csv = CsvWriter.Sglobi(["A", "B"], []);

        Assert.StartsWith(CsvWriter.Bom, csv, StringComparison.Ordinal);
    }

    /// <summary>
    /// Разделителят е ТОЧКА И ЗАПЕТАЯ: Excel на локал с десетична запетая чете
    /// файл със запетаи като ЕДНА колона.
    /// </summary>
    [Fact]
    public void Razdelitelyat_e_tochka_i_zapetaya()
    {
        var red = CsvWriter.Red(["edno", "dve", "tri"]);

        Assert.Equal("edno;dve;tri\r\n", red);
    }

    [Fact]
    public void Noviyat_red_e_CRLF()
    {
        var csv = CsvWriter.Sglobi(["A"], [["1"]]);

        Assert.Contains("A\r\n1\r\n", csv, StringComparison.Ordinal);
    }

    [Fact]
    public void Zaglavniyat_red_e_parviyat()
    {
        var csv = CsvWriter.Sglobi(["Nomer", "Suma"], [["PERO-1", "10,00"]]);

        var redove = csv.Replace(CsvWriter.Bom, string.Empty, StringComparison.Ordinal)
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal("Nomer;Suma", redove[0]);
        Assert.Equal("PERO-1;10,00", redove[1]);
    }

    // --- Екраниране ---------------------------------------------------------------

    [Fact]
    public void Pole_s_razdelitel_se_obgrazhda_v_kavichki()
    {
        Assert.Equal("\"edno;dve\"", CsvWriter.Pole("edno;dve"));
    }

    [Fact]
    public void Kavichkata_vatre_se_udvoyava()
    {
        Assert.Equal("\"kazva \"\"da\"\"\"", CsvWriter.Pole("kazva \"da\""));
    }

    [Theory]
    [InlineData("red\nvtori")]
    [InlineData("red\r\nvtori")]
    public void Pole_s_nov_red_se_obgrazhda(string stoynost)
    {
        Assert.StartsWith("\"", CsvWriter.Pole(stoynost), StringComparison.Ordinal);
    }

    [Fact]
    public void Obiknoveno_pole_ne_se_obgrazhda()
    {
        Assert.Equal("Pisalka Atlas", CsvWriter.Pole("Pisalka Atlas"));
    }

    [Fact]
    public void Prazno_pole_e_prazen_niz()
    {
        Assert.Equal(string.Empty, CsvWriter.Pole(null));
        Assert.Equal(string.Empty, CsvWriter.Pole(string.Empty));
    }

    // --- Формулите ------------------------------------------------------------------

    /// <summary>
    /// Excel чете `=1+1` в клетка като ФОРМУЛА. Отчетът носи имена на продукти
    /// и бележки от клиенти — текст, писан отвън.
    /// </summary>
    [Theory]
    [InlineData("=1+1")]
    [InlineData("+SUM(A1)")]
    [InlineData("-2+3")]
    [InlineData("@cmd")]
    public void Vodeshtiyat_znak_za_formula_se_obezvrezhda(string opasno)
    {
        var pole = CsvWriter.Pole(opasno);

        Assert.StartsWith("'", pole, StringComparison.Ordinal);
    }

    [Fact]
    public void Znak_v_sredata_ne_se_pipa()
    {
        Assert.Equal("A=B", CsvWriter.Pole("A=B"));
    }

    // --- Числа и дати -----------------------------------------------------------------

    /// <summary>
    /// Десетичният знак е ЗАПЕТАЯ: „38.59“ в клетка на български Excel е
    /// текст, не число, и не се сумира.
    /// </summary>
    [Fact]
    public void Parite_sa_sas_zapetaya_i_dve_desetichni()
    {
        Assert.Equal("38,59", CsvWriter.Pari(38.59m));
        Assert.Equal("40,00", CsvWriter.Pari(40m));
        Assert.Equal("0,00", CsvWriter.Pari(0m));
    }

    [Fact]
    public void Parite_ne_nosyat_znak_za_valuta()
    {
        Assert.DoesNotContain("€", CsvWriter.Pari(10m), StringComparison.Ordinal);
    }

    /// <summary>
    /// Датата е ISO: подрежда се вярно и като текст, и се чете като дата от
    /// Excel.
    /// </summary>
    [Fact]
    public void Datata_e_ISO()
    {
        Assert.Equal("2026-12-24", CsvWriter.Data(new DateOnly(2026, 12, 24)));
    }

    [Fact]
    public void Datata_s_chas_e_ISO_bez_sekundi()
    {
        var koga = new DateTimeOffset(2026, 12, 24, 18, 5, 42, TimeSpan.Zero);

        Assert.Equal("2026-12-24 18:05", CsvWriter.Data(koga));
    }

    // --- Цялото --------------------------------------------------------------------

    [Fact]
    public void Kirilicata_ostava_kirilica()
    {
        var csv = CsvWriter.Sglobi(["Продукт"], [["Писалка Атлас"]]);

        Assert.Contains("Продукт", csv, StringComparison.Ordinal);
        Assert.Contains("Писалка Атлас", csv, StringComparison.Ordinal);
    }
}
