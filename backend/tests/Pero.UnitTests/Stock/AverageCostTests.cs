using Pero.Domain.Stock;

namespace Pero.UnitTests.Stock;

/// <summary>Среднопретеглената доставна цена при получена стока (задача „… „Печалба““, 2.5).</summary>
public class AverageCostTests
{
    [Theory]
    [InlineData(20, 40.00, 10, 46.00, 42.0000)]
    [InlineData(5, 42.00, 10, 45.00, 44.0000)]
    [InlineData(3, 10.00, 4, 10.01, 10.0057)]
    [InlineData(0, 42.00, 10, 45.00, 45.0000)]
    public void Tablicata_ot_zadanieto(int nalichni, decimal segashna, int polucheni, decimal platena, decimal nova)
    {
        Assert.Equal(nova, AverageCost.Smetni(nalichni, segashna, polucheni, platena));
    }

    [Fact]
    public void Bez_segashna_cena_novata_e_platenata()
    {
        Assert.Equal(45.0000m, AverageCost.Smetni(8, null, 10, 45.00m));
    }

    [Fact]
    public void Pri_otricatelni_nalichni_novata_e_platenata()
    {
        // „Налични“ може да е под нулата след ръчна корекция; тогава старата цена не тежи.
        Assert.Equal(45.0000m, AverageCost.Smetni(-3, 42.00m, 10, 45.00m));
    }

    [Fact]
    public void Chetiri_znaka_sled_zapetayata_navan_ot_nulata()
    {
        // (1 × 0,00005 + 1 × 0,00010) / 2 = 0,000075 → 0,0001.
        Assert.Equal(0.0001m, AverageCost.Smetni(1, 0.00005m, 1, 0.0001m));

        var nova = AverageCost.Smetni(7, 13.13m, 3, 9.99m);

        Assert.Equal(decimal.Round(nova, 4), nova);
        Assert.Equal(12.1880m, nova);
    }
}
