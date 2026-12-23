using Pero.Application.Email;
using Pero.Application.Stock;

namespace Pero.UnitTests.Email;

/// <summary>
/// Напомнянето за ниска наличност (Ф2.2).
///
/// Предметът е онова, което прави писмото четимо: един списък вместо много
/// писма, изчерпаното казано с дума, и подредба по спешност — за да може
/// човек, който има време за три реда, да прочете правилните три.
/// </summary>
public class LowStockEmailTests
{
    private const string Vrazka = "https://panel.pero.test/sklad";

    private static LowStockRow Red(string ime, int nalichnost, int? prag = 5, string? sku = "A-1") =>
        new(ime, "Черен", sku, nalichnost, prag);

    [Fact]
    public void Zaglavieto_broi_variantite()
    {
        var pismo = LowStockEmail.Sglobi([Red("Писалка", 2), Red("Химикалка", 1)], Vrazka);

        Assert.Equal(LowStockEmail.Kind, pismo.Kind);
        Assert.Contains("2", pismo.Subject, StringComparison.Ordinal);
        Assert.Contains("привършване", pismo.Subject, StringComparison.Ordinal);
    }

    /// <summary>
    /// Изчерпаните се броят ОТДЕЛНО в заглавието: „изчерпан“ е продажба,
    /// която вече не се случва, а „на привършване“ е такава, която може да се
    /// спаси.
    /// </summary>
    [Fact]
    public void Izcherpanite_se_broyat_otdelno_v_zaglavieto()
    {
        var pismo = LowStockEmail.Sglobi([Red("Писалка", 0), Red("Химикалка", 2)], Vrazka);

        Assert.Contains("изчерпан", pismo.Subject, StringComparison.Ordinal);
        Assert.Contains("под прага", pismo.Subject, StringComparison.Ordinal);
    }

    [Fact]
    public void Edno_izcherpano_e_v_ednichestveno_chislo()
    {
        var pismo = LowStockEmail.Sglobi([Red("Писалка", 0)], Vrazka);

        Assert.Contains("1 изчерпан,", pismo.Subject, StringComparison.Ordinal);
        Assert.DoesNotContain("изчерпани", pismo.Subject, StringComparison.Ordinal);
    }

    [Fact]
    public void Izcherpanoto_se_kazva_s_duma_ne_s_nula()
    {
        var pismo = LowStockEmail.Sglobi([Red("Писалка", 0)], Vrazka);

        Assert.Contains("изчерпан", pismo.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Redovete_nosyat_imeto_etiketa_i_nomera()
    {
        var pismo = LowStockEmail.Sglobi([Red("Писалка Атлас", 2, 5, "PER-001")], Vrazka);

        // В HTML разделителят минава през `HtmlEncode` и става `&#183;` —
        // затова се проверяват двете страни, не целият ред.
        Assert.Contains("Писалка Атлас", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("Черен", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("PER-001", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("Писалка Атлас · Черен", pismo.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Pismoto_vodi_kam_sklada_v_panela()
    {
        var pismo = LowStockEmail.Sglobi([Red("Писалка", 2)], Vrazka);

        Assert.Contains(Vrazka, pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains(Vrazka, pismo.TextBody, StringComparison.Ordinal);
    }

    /// <summary>
    /// Текстовата версия е пълна, не огризка: пощенски клиент без HTML трябва
    /// да получи същия списък.
    /// </summary>
    [Fact]
    public void Tekstovata_versiya_nosi_vsichki_redove()
    {
        var pismo = LowStockEmail.Sglobi(
            [Red("Първа", 0), Red("Втора", 1), Red("Трета", 2)],
            Vrazka);

        Assert.Contains("Първа", pismo.TextBody, StringComparison.Ordinal);
        Assert.Contains("Втора", pismo.TextBody, StringComparison.Ordinal);
        Assert.Contains("Трета", pismo.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("<", pismo.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Opasniyat_tekst_se_obezvrezhda()
    {
        var pismo = LowStockEmail.Sglobi(
            [new LowStockRow("<script>alert(1)</script>", null, null, 0, 3)],
            Vrazka);

        Assert.DoesNotContain("<script>", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", pismo.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Bez_etiket_se_pokazva_samo_imeto()
    {
        var pismo = LowStockEmail.Sglobi(
            [new LowStockRow("Писалка", null, "PER-002", 1, 4)],
            Vrazka);

        Assert.Contains("Писалка", pismo.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Писалка ·", pismo.HtmlBody, StringComparison.Ordinal);
    }
}
