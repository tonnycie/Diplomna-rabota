using Pero.Domain.Stock;

namespace Pero.UnitTests.Stock;

public class LowStockTests
{
    [Theory]
    [InlineData(2, 3, true)]
    [InlineData(3, 3, true)]
    [InlineData(4, 3, false)]
    [InlineData(0, 3, true)]
    public void Pragat_vklyuchva_ravenstvoto(int nalichnost, int prag, bool ochakvano) =>
        Assert.Equal(ochakvano, LowStock.PodPraga(new NalichnostFakti("X", nalichnost, prag)));

    /// <summary>
    /// Вариант без праг НЕ се следи. Това е изричен избор на търговеца, не
    /// липса на настройка: писалка, от която държи по една бройка, не бива да
    /// влиза в писмото всеки ден.
    /// </summary>
    [Fact]
    public void Variant_bez_prag_ne_se_sledi() =>
        Assert.False(LowStock.PodPraga(new NalichnostFakti("X", 0, null)));

    [Theory]
    [InlineData(0, true)]
    [InlineData(-1, true)]
    [InlineData(1, false)]
    public void Izcherpanoto_e_otdelen_vapros(int nalichnost, bool ochakvano) =>
        Assert.Equal(ochakvano, LowStock.Izcherpan(new NalichnostFakti("X", nalichnost, null)));

    /// <summary>
    /// Спешността е ОТНОШЕНИЕ, не разлика: две от три е по-спешно от пет от
    /// двайсет, макар петте да са повече бройки.
    /// </summary>
    [Fact]
    public void Speshnostta_e_otnoshenie()
    {
        var malko = LowStock.Speshnost(new NalichnostFakti("A", 2, 3));
        var mnogo = LowStock.Speshnost(new NalichnostFakti("B", 5, 20));

        Assert.True(mnogo < malko, $"{mnogo} трябва да е по-спешно от {malko}");
    }

    [Fact]
    public void Izcherpanoto_e_nay_speshno()
    {
        var izcherpan = LowStock.Speshnost(new NalichnostFakti("A", 0, 5));
        var nisak = LowStock.Speshnost(new NalichnostFakti("B", 1, 5));

        Assert.Equal(0d, izcherpan);
        Assert.True(izcherpan < nisak);
    }

    [Fact]
    public void Variant_bez_prag_e_nay_nazad()
    {
        var bezPrag = LowStock.Speshnost(new NalichnostFakti("A", 7, null));
        var sPrag = LowStock.Speshnost(new NalichnostFakti("B", 7, 10));

        Assert.True(sPrag < bezPrag);
    }

    /// <summary>
    /// Изчерпан вариант без праг все пак е най-спешен: нула бройки е факт, а
    /// не предупреждение.
    /// </summary>
    [Fact]
    public void Izcherpan_bez_prag_e_nay_speshen() =>
        Assert.Equal(0d, LowStock.Speshnost(new NalichnostFakti("A", 0, null)));

    [Fact]
    public void Podredbata_e_po_speshnost_posle_po_sku()
    {
        var redove = new[]
        {
            new NalichnostFakti("C", 5, 20),
            new NalichnostFakti("B", 0, 3),
            new NalichnostFakti("A", 0, 3),
            new NalichnostFakti("D", 2, 3),
        };

        var podredeni = LowStock.Podredi(redove, red => red);

        Assert.Equal(["A", "B", "C", "D"], podredeni.Select(red => red.Sku));
    }
}
