using Pero.Domain.Common;

namespace Pero.UnitTests.Common;

public class MoneyTests
{
    [Fact]
    public void Kursat_e_fiksiraniyat()
    {
        Assert.Equal(1.95583m, Money.EvroKamLeva);
    }

    [Theory]
    [InlineData(1, 1.96)]
    [InlineData(10, 19.56)]
    [InlineData(249, 487.00)]
    [InlineData(0, 0)]
    public void Levovata_ravnostoynost_e_do_stotinka(decimal evro, decimal ochakvano)
    {
        Assert.Equal(ochakvano, Money.Leva(evro));
    }

    /// <summary>
    /// Точно половин стотинка се закръгля НАГОРЕ. Подразбирането на .NET е
    /// „към четното“ и дава 0,12 за 0,125 — в търговията това е невярно.
    /// </summary>
    [Fact]
    public void Polovin_stotinka_se_zakragliya_nagore()
    {
        Assert.Equal(0.13m, Math.Round(0.125m, 2, MidpointRounding.AwayFromZero));
        Assert.Equal(0.12m, Math.Round(0.125m, 2));
    }

    [Fact]
    public void Prazna_cena_ostava_prazna()
    {
        Assert.Null(Money.Leva((decimal?)null));
        Assert.Equal(19.56m, Money.Leva((decimal?)10m));
    }
}
