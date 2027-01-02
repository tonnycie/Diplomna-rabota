using System.Text;
using Pero.Application.Reports;
using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// PDF на справка (задача „Анализи → Приходи“, 4.5).
///
/// Тук товарителница не се прави никъде — затова тези тестове доказват и
/// че справката тръгва с настройките на библиотеката сама, без статичния
/// конструктор на `WaybillDocument`.
/// </summary>
public class ReportPdfTests
{
    private static readonly DateTimeOffset Izgotveno = new(2026, 12, 31, 10, 20, 0, TimeSpan.Zero);

    private static ReportTable Tablica(IEnumerable<string> imena) =>
        ReportTables.Sglobi<string, int>(
            "Продукти",
            "1–30 дек. 2026",
            ["Търсене: „Lamy“"],
            "3 продукта · 14 бройки · 608,37 € чисти продажби · 6 поръчки",
            [
                new("name", "Заглавие на продукта", ReportColumnKind.Text, ime => ime, sbor => $"Общо: {sbor} продукта"),
                new("items", "Разпродадени продукти", ReportColumnKind.Integer, _ => 12345, sbor => sbor),
                new("net", "Чисти продажби (без ДДС)", ReportColumnKind.Money, _ => 2682.10m, _ => 608.37m),
                new("stock", "Наличност", ReportColumnKind.Integer, _ => "Не се следи", _ => string.Empty),
                new("day", "Дата", ReportColumnKind.Date, _ => new DateOnly(2026, 12, 30), _ => null),
            ],
            imena,
            3);

    [Fact]
    public void Spravkata_e_pdf_i_bez_tovaritelnica()
    {
        var pdf = ReportPdfDocument.Generiray(Tablica(["Писалка Атлас", "Химикалка", "Ролер"]), Izgotveno);

        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        Assert.True(pdf.Length > 1000);
    }

    /// <summary>Емоджито се маха само в PDF; документът не пада, а знакът ‹›„“ остава.</summary>
    [Fact]
    public void Emodzhi_v_imeto_ne_spira_pdf()
    {
        Assert.Equal("Писалка Перо ›", PdfZnaci.Ochisti("Писалка 🖋 Перо ›"));

        var pdf = ReportPdfDocument.Generiray(Tablica(["Писалка 🖋 Перо ›", "👨‍👩‍👧", "  "]), Izgotveno);

        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
    }

    [Theory]
    [InlineData("Писалка 🖋 Перо ›", "Писалка Перо ›")]
    [InlineData("🖋", "—")]
    [InlineData("", "—")]
    [InlineData(null, "—")]
    [InlineData("ред\nвтори\tтрети", "ред втори трети")]
    [InlineData("Lamy™ № 5 – „нов“ 9,90 €", "Lamy™ № 5 – „нов“ 9,90 €")]
    [InlineData("Перо" + "\u200D" + "писалка", "Перописалка")]
    [InlineData("Écriture déjà", "Écriture déjà")]
    public void Ochistvaneto_po_spisaka(string? vhod, string ochakvano)
    {
        Assert.Equal(ochakvano, PdfZnaci.Ochisti(vhod));
    }

    /// <summary>
    /// Списъкът с позволени знаци се доказва: PDF с ВСЕКИ позволен знак при
    /// включено шумно падане. Падне ли, знакът излиза от списъка.
    /// </summary>
    [Fact]
    public void Vseki_pozvolen_znak_se_risuva_s_arial()
    {
        var znaci = PdfZnaci.VsichkiPozvoleni()
            .Select(char.ConvertFromUtf32)
            .ToList();

        // Редове по 40 знака: всеки ред е клетка в таблицата.
        var redove = znaci
            .Select((znak, index) => (znak, index))
            .GroupBy(par => par.index / 40)
            .Select(grupa => string.Concat(grupa.Select(par => par.znak)))
            .ToList();

        var pdf = ReportPdfDocument.Generiray(Tablica(redove), Izgotveno);

        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        Assert.Equal(PdfZnaci.VsichkiPozvoleni().Count(), znaci.Count);
        Assert.True(znaci.Count > 400);
    }
}
