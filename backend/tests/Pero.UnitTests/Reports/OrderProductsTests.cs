using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Продуктите на една поръчка (задача „Анализи → четири справки“, 2.6):
/// гравирането е част от реда (Р98), затова един продукт с два надписа е на
/// два реда — в справката е един запис със сбора на бройките.
/// </summary>
public class OrderProductsTests
{
    [Fact]
    public void Dva_nadpisa_na_edin_produkt_sa_edin_zapis()
    {
        var produkti = OrderProducts.Saberi(
        [
            new OrderProductLine("p1", "Писалка Атлас", 1, 41.67m),
            new OrderProductLine("p1", "Писалка Атлас", 2, 83.33m),
        ]);

        Assert.Equal([new OrderProduct("Писалка Атлас", 3)], produkti);
    }

    [Fact]
    public void Podredbata_e_po_stoynost_nizhodyashto()
    {
        var produkti = OrderProducts.Saberi(
        [
            new OrderProductLine("b", "Справочна писалка Б", 3, 22.50m),
            new OrderProductLine("a", "Справочна писалка А", 1, 75.00m),
        ]);

        Assert.Equal(["Справочна писалка А", "Справочна писалка Б"], produkti.Select(produkt => produkt.Ime));
    }

    [Fact]
    public void Pri_ednakva_stoynost_e_po_ime()
    {
        var produkti = OrderProducts.Saberi(
        [
            new OrderProductLine("v", "Вечна писалка", 1, 10m),
            new OrderProductLine("a", "Атлас", 1, 10m),
            new OrderProductLine("b", "Бележник", 2, 10m),
        ]);

        Assert.Equal(["Атлас", "Бележник", "Вечна писалка"], produkti.Select(produkt => produkt.Ime));
    }

    /// <summary>Изтритият продукт е със своя ключ от поръчката и не се слива с друг.</summary>
    [Fact]
    public void Iztrit_produkt()
    {
        var produkti = OrderProducts.Saberi(
        [
            new OrderProductLine("n:Изтрита писалка\u001fSP-DEL", "Изтрита писалка", 1, 9.19m),
            new OrderProductLine("p2", "Справочна писалка В", 1, 38.30m),
            new OrderProductLine("n:Изтрита писалка\u001fSP-DEL", "Изтрита писалка", 1, 9.19m),
        ]);

        Assert.Equal(
            [new OrderProduct("Справочна писалка В", 1), new OrderProduct("Изтрита писалка", 2)],
            produkti);
    }
}
