using Pero.Application.Reports;
using Pero.Domain.Orders;
using Pero.Domain.Reports;
using Pero.Domain.Stock;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Таблиците на файловете на четирите нови справки (задача „Анализи → четири
/// справки“, Етап 5): заглавията, бележките под периода в PDF, липсващото и
/// знаците, които PDF трябва да пази.
/// </summary>
public class ReportExportChetiriTests
{
    private static readonly ReportRange Dekemvri = new(new DateOnly(2024, 12, 1), new DateOnly(2024, 12, 30));

    [Fact]
    public void Znacite_na_spravkite_minavat_v_pdf()
    {
        Assert.All(new[] { '×', '›', '·', '—' }, znak => Assert.True(PdfZnaci.Pozvolen(znak), $"„{znak}“"));
        Assert.Equal("Писалка × 3", PdfZnaci.Ochisti("Писалка × 3"));
        Assert.Equal("Писалки › Lamy", PdfZnaci.Ochisti("Писалки › Lamy"));
        Assert.Equal("Процент · 15%", PdfZnaci.Ochisti("Процент · 15%"));
    }

    // --- Поръчки --------------------------------------------------------------------------

    private static OrderReportAll Porachki(string pokazvane) => new(
        Dekemvri,
        [
            new OrderReportRow(Guid.NewGuid(), new DateOnly(2024, 12, 5), "SP24-S2", CustomerCategory.Returning,
                [new OrderReportProduct("Справочна писалка А", 1), new OrderReportProduct("Справочна писалка Б", 3)], 4, "SPR10", 97.50m),
            new OrderReportRow(Guid.NewGuid(), new DateOnly(2024, 12, 2), "SP24-S1", CustomerCategory.New,
                [new OrderReportProduct("Справочна писалка А", 1)], 1, null, 83.33m),
        ],
        new OrderReportTotals(2, 2, 2, 5, 1, 180.83m),
        pokazvane);

    [Fact]
    public void Porachki_kolonite_i_redovete()
    {
        var (tablica, nepoznata) = OrderReportExport.Tablica(Porachki(OrderReportShow.All), null);

        Assert.Null(nepoznata);
        Assert.Equal("Поръчки", tablica!.Zaglavie);
        Assert.Equal(
            ["Дата", "Поръчка", "Тип на клиента", "Продукти", "Разпродадени продукти", "Код за отстъпка", "Чисти продажби (без ДДС)"],
            tablica.Koloni.Select(kolona => kolona.Zaglavie));
        Assert.Equal(["date", "number", "customerType", "products", "items", "coupon", "net"], tablica.Koloni.Select(kolona => kolona.Klyuch));
        Assert.Equal(
            [new DateOnly(2024, 12, 5), "SP24-S2", "Връщащ се", "Справочна писалка А | Справочна писалка Б × 3", 4, "SPR10", 97.50m],
            tablica.Redove[0]);
        Assert.Equal("Нов", tablica.Redove[1][2]);

        // Поръчка без код е с празна клетка — „—“ пише PDF-ът.
        Assert.Equal(string.Empty, tablica.Redove[1][5]);
        Assert.Equal(["Общо: 2 поръчки", string.Empty, string.Empty, string.Empty, 5, string.Empty, 180.83m], tablica.Obshto);
        Assert.Equal("2 поръчки · 2 клиенти · 2 продукта · 5 бройки · 1 код · 180,83 € чисти продажби", tablica.Sbor);
        Assert.Empty(tablica.Belezhki);
    }

    [Theory]
    [InlineData(OrderReportShow.Coupon, "Показани: с код за отстъпка")]
    [InlineData(OrderReportShow.New, "Показани: нови клиенти")]
    [InlineData(OrderReportShow.Returning, "Показани: връщащи се клиенти")]
    [InlineData(OrderReportShow.Regular, "Показани: редовни клиенти")]
    public void Porachki_filtarat_e_pod_perioda(string pokazvane, string belezhka)
    {
        var (tablica, _) = OrderReportExport.Tablica(Porachki(pokazvane), ["net"]);

        Assert.Equal([belezhka], tablica!.Belezhki);

        // Първата колона е винаги вътре.
        Assert.Equal(["date", "net"], tablica.Koloni.Select(kolona => kolona.Klyuch));
    }

    // --- Вариации ----------------------------------------------------------------------------

    private static VariationReportAll Variacii(int izbrani = 0, string? model = null, string? tarsene = null) => new(
        Dekemvri,
        [
            new VariationReportRow(Guid.NewGuid(), "Справочна писалка А", "SP-A", null, false, 3, 250.07m, 3, 2, StockState.Low, 3, true),
            new VariationReportRow(Guid.NewGuid(), "Справочна писалка В", null, null, false, 4, 159.11m, 3, 2, StockState.InStock, 0, false),
            new VariationReportRow(Guid.NewGuid(), "Справочна писалка Г", "SP-G", null, false, 0, 0m, 0, 2, StockState.OutOfStock, 0, true),
        ],
        new VariationReportTotals(3, 7, 409.18m, 6),
        izbrani,
        model,
        tarsene);

    [Fact]
    public void Variacii_kolonite_i_redovete()
    {
        var (tablica, _) = VariationReportExport.Tablica(Variacii(), null);

        Assert.Equal("Вариации", tablica!.Zaglavie);
        Assert.Equal(
            ["Заглавие на продукта", "Код", "Разпродадени продукти", "Чисти продажби (без ДДС)", "Поръчки", "Статус", "Наличност"],
            tablica.Koloni.Select(kolona => kolona.Zaglavie));
        Assert.Equal(["name", "sku", "items", "net", "orders", "status", "stock"], tablica.Koloni.Select(kolona => kolona.Klyuch));
        Assert.Equal(["Справочна писалка А", "SP-A", 3, 250.07m, 3, "На привършване", 3], tablica.Redove[0]);
        Assert.Equal(["Справочна писалка В", string.Empty, 4, 159.11m, 3, "В наличност", "Не се следи"], tablica.Redove[1]);
        Assert.Equal("Изчерпан", tablica.Redove[2][5]);
        Assert.Equal(["Общо: 3 вариации", string.Empty, 7, 409.18m, 6, string.Empty, string.Empty], tablica.Obshto);
        Assert.Equal("3 вариации · 7 бройки · 409,18 € чисти продажби · 6 поръчки", tablica.Sbor);
        Assert.Empty(tablica.Belezhki);
    }

    [Fact]
    public void Variacii_filtarat_e_pod_perioda()
    {
        Assert.Equal(["Модел: Справочна писалка А"], VariationReportExport.Tablica(Variacii(model: "Справочна писалка А"), null).Tablica!.Belezhki);
        Assert.Equal(["Избрани вариации: 2"], VariationReportExport.Tablica(Variacii(izbrani: 2), null).Tablica!.Belezhki);
        Assert.Equal(["Търсене: „Атлас“"], VariationReportExport.Tablica(Variacii(tarsene: "Атлас"), null).Tablica!.Belezhki);
    }

    // --- Категории ----------------------------------------------------------------------------

    private static CategoryReportAll Kategorii(int izbrani = 0, string? tarsene = null) => new(
        Dekemvri,
        [
            new CategoryReportRow(Guid.NewGuid(), ["Сцена писане", "Сцена писалки"], 10, 305.07m, 2, 5),
            new CategoryReportRow(null, ["Без категория"], 1, 9.19m, 1, 1),
        ],
        new CategoryReportTotals(1, 11, 314.26m, 3, 6),
        izbrani,
        tarsene);

    [Fact]
    public void Kategorii_kolonite_redovete_i_belezhkata()
    {
        var (tablica, _) = CategoryReportExport.Tablica(Kategorii(), null);

        Assert.Equal("Категории", tablica!.Zaglavie);
        Assert.Equal(
            ["Категория", "Разпродадени продукти", "Чисти продажби (без ДДС)", "Продукти", "Поръчки"],
            tablica.Koloni.Select(kolona => kolona.Zaglavie));
        Assert.Equal(["category", "items", "net", "products", "orders"], tablica.Koloni.Select(kolona => kolona.Klyuch));
        Assert.Equal(["Сцена писане › Сцена писалки", 10, 305.07m, 2, 5], tablica.Redove[0]);
        Assert.Equal(["Без категория", 1, 9.19m, 1, 1], tablica.Redove[1]);
        Assert.Equal(["Общо: 1 категория", 11, 314.26m, 3, 6], tablica.Obshto);
        Assert.Equal("1 категория · 11 бройки · 314,26 € чисти продажби · 3 продукта · 6 поръчки", tablica.Sbor);
        Assert.Equal(["Продажба в няколко категории се брои във всяка. „Общо“ я брои веднъж."], tablica.Belezhki);
    }

    [Fact]
    public void Kategorii_filtarat_e_pod_perioda()
    {
        Assert.Equal("Избрани категории: 2", CategoryReportExport.Tablica(Kategorii(izbrani: 2), null).Tablica!.Belezhki[0]);
        Assert.Equal("Търсене: „писалки“", CategoryReportExport.Tablica(Kategorii(tarsene: "писалки"), null).Tablica!.Belezhki[0]);
    }

    // --- Кодове ---------------------------------------------------------------------------------

    private static CouponReportAll Kodove(int izbrani = 0) => new(
        Dekemvri,
        [
            new CouponReportRow("c:1", "SPR10", null, 2, 1, 20.00m, CouponKind.Procent, 0.10m,
                new DateTimeOffset(2024, 12, 1, 0, 0, 0, TimeSpan.FromHours(2)),
                new DateTimeOffset(2024, 12, 31, 0, 0, 0, TimeSpan.FromHours(2)),
                CouponState.Expired),
            new CouponReportRow("t:SPRSTAR", "SPRSTAR", null, 1, 0, 4.17m, null, null, null, null, null),
            new CouponReportRow("c:2", "SPR5", "Пет евро", 0, 0, 0m, CouponKind.Suma, 5m, null, null, CouponState.Valid),
        ],
        new CouponReportTotals(3, 3, 1, 24.17m),
        izbrani,
        null);

    [Fact]
    public void Kodove_kolonite_i_redovete()
    {
        var (tablica, _) = CouponReportExport.Tablica(Kodove(), null);

        Assert.Equal("Кодове за отстъпка", tablica!.Zaglavie);
        Assert.Equal(
            ["Код", "Поръчки", "Върнати", "Намаление (без ДДС)", "Валидност", "Вид"],
            tablica.Koloni.Select(kolona => kolona.Zaglavie));
        Assert.Equal(["code", "orders", "returned", "amount", "validity", "kind"], tablica.Koloni.Select(kolona => kolona.Klyuch));
        Assert.Equal(["SPR10", 2, 1, 20.00m, "1–31 дек. 2024 (изтекъл)", "Процент · 10%"], tablica.Redove[0]);

        // Код без запис на купона: празни клетки.
        Assert.Equal(["SPRSTAR", 1, 0, 4.17m, string.Empty, string.Empty], tablica.Redove[1]);
        Assert.Equal(["SPR5", 0, 0, 0m, "безсрочен", "Сума · 5,00 €"], tablica.Redove[2]);
        Assert.Equal(["Общо: 3 кода", 3, 1, 24.17m, string.Empty, string.Empty], tablica.Obshto);
        Assert.Equal("3 кода · 3 поръчки · 1 върната · 24,17 € намаление", tablica.Sbor);
        Assert.Equal(["Избрани кодове: 2"], CouponReportExport.Tablica(Kodove(2), null).Tablica!.Belezhki);
    }

    [Fact]
    public void Nepoznata_kolona_se_kazva()
    {
        Assert.Equal("cena", OrderReportExport.Tablica(Porachki(OrderReportShow.All), ["cena"]).Nepoznata);
        Assert.Equal("cena", VariationReportExport.Tablica(Variacii(), ["cena"]).Nepoznata);
        Assert.Equal("cena", CategoryReportExport.Tablica(Kategorii(), ["cena"]).Nepoznata);
        Assert.Equal("cena", CouponReportExport.Tablica(Kodove(), ["cena"]).Nepoznata);
    }
}
