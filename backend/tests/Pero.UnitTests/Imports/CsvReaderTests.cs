using Pero.Domain.Imports;

namespace Pero.UnitTests.Imports;

/// <summary>
/// Истинският CSV четец. Предметът е капанът „ред 13“ от реалния WooCommerce
/// файл: многоредово поле в кавички, което split по нов ред би разкъсал.
/// </summary>
public class CsvReaderTests
{
    [Fact]
    public void Prost_fayl_se_chete()
    {
        var tablica = CsvReader.Parse("A,B\r\n1,2\r\n3,4\r\n");

        Assert.Equal(["A", "B"], tablica.Headers);
        Assert.Equal(2, tablica.Rows.Count);
        Assert.Equal(["1", "2"], tablica.Rows[0].Fields);
        Assert.Equal(',', tablica.Delimiter);
    }

    [Fact]
    public void Mnogoredovo_pole_v_kavichki_e_edin_zapis()
    {
        var tablica = CsvReader.Parse("Ime,Opisanie\r\nPero,\"red parvi\r\nred vtori\r\nred treti\"\r\nAtlas,prosto\r\n");

        Assert.Equal(2, tablica.Rows.Count);
        Assert.Equal("red parvi\r\nred vtori\r\nred treti", tablica.Rows[0].Fields[1]);

        // Физическият ред на втория запис помни трите реда на първия.
        Assert.Equal(2, tablica.Rows[0].LineNumber);
        Assert.Equal(5, tablica.Rows[1].LineNumber);
    }

    [Fact]
    public void Udvoenata_kavichka_e_edna_kavichka()
    {
        var tablica = CsvReader.Parse("A\r\n\"kazva \"\"da\"\"\"\r\n");

        Assert.Equal("kazva \"da\"", tablica.Rows[0].Fields[0]);
    }

    [Fact]
    public void BOM_ne_vliza_v_parvoto_zaglavie()
    {
        var tablica = CsvReader.Parse("\uFEFFID,Ime\r\n1,Pero\r\n");

        Assert.Equal("ID", tablica.Headers[0]);
    }

    [Theory]
    [InlineData("A;B\r\n1;2\r\n", ';')]
    [InlineData("A\tB\r\n1\t2\r\n", '\t')]
    [InlineData("A,B\r\n1,2\r\n", ',')]
    public void Razdelitelyat_se_razpoznava(string tekst, char ochakvan)
    {
        var tablica = CsvReader.Parse(tekst);

        Assert.Equal(ochakvan, tablica.Delimiter);
        Assert.Equal(["1", "2"], tablica.Rows[0].Fields);
    }

    /// <summary>Разделител в кавички не се брои: „GTIN, UPC, EAN…“ не прави файла ;-файл.</summary>
    [Fact]
    public void Razdelitel_v_kavichki_ne_zablouzhdava_razpoznavaneto()
    {
        var tablica = CsvReader.Parse("ID;\"Ime, dalgo\"\r\n1;Pero\r\n");

        Assert.Equal(';', tablica.Delimiter);
        Assert.Equal("Ime, dalgo", tablica.Headers[1]);
    }

    [Fact]
    public void LF_bez_CR_sashto_e_nov_red()
    {
        var tablica = CsvReader.Parse("A,B\n1,2\n3,4");

        Assert.Equal(2, tablica.Rows.Count);
    }

    [Fact]
    public void Po_kas_red_se_dopalva_a_po_dalag_se_rezhe()
    {
        var tablica = CsvReader.Parse("A,B,C\r\n1\r\n1,2,3,4\r\n");

        Assert.Equal(["1", "", ""], tablica.Rows[0].Fields);
        Assert.Equal(["1", "2", "3"], tablica.Rows[1].Fields);
    }

    [Fact]
    public void Prazen_posleden_red_ne_e_zapis()
    {
        var tablica = CsvReader.Parse("A\r\n1\r\n\r\n");

        Assert.Single(tablica.Rows);
    }

    /// <summary>Реалният файл: 13 логически реда, не 18 физически (бележка 1 от имплементацията).</summary>
    [Fact]
    public void Realniyat_WooCommerce_fayl_ima_13_zapisa()
    {
        var pat = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..",
            "Pero.IntegrationTests", "Fixtures", "wc-product-export-28-12-2026.csv");

        if (!File.Exists(pat))
        {
            // Пуснато извън пълното решение — няма как да се провери.
            return;
        }

        var tablica = CsvReader.Parse(File.ReadAllText(pat));

        Assert.Equal(58, tablica.Headers.Count);
        Assert.Equal(13, tablica.Rows.Count);
    }
}
