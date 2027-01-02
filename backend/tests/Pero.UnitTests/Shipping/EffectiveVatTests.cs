using Pero.Domain.Shipping;

namespace Pero.UnitTests.Shipping;

/// <summary>Действащата ставка на ДДС за нова поръчка (задача „Доставка с карта … данъци“, 2.3).</summary>
public class EffectiveVatTests
{
    [Fact]
    public void Registrirana_firma_polzva_zapisanata_stavka()
    {
        Assert.Equal(0.20m, VatBreakdown.Deystvashta("true", "0.20"));
        Assert.Equal(0.09m, VatBreakdown.Deystvashta("True", "0.09"));
    }

    [Fact]
    public void Bez_registraciya_stavkata_e_nula()
    {
        // Цената не се сменя (решение 8): сменя се само данъкът вътре в нея.
        Assert.Equal(0m, VatBreakdown.Deystvashta("false", "0.20"));
        Assert.Equal(0m, VatBreakdown.Deystvashta("False", null));
    }

    [Fact]
    public void Lipsvashta_nastroyka_znachi_registrirana()
    {
        // Както е работело досега: магазинът е смятал 20%.
        Assert.Equal(0.20m, VatBreakdown.Deystvashta(null, "0.20"));
        Assert.Equal(0.20m, VatBreakdown.Deystvashta(string.Empty, null));
        Assert.True(VatBreakdown.Registrirana(null));
        Assert.True(VatBreakdown.Registrirana("  "));
    }

    [Fact]
    public void Nechetimata_nastroyka_ne_mahe_danaka_malchalivo()
    {
        Assert.True(VatBreakdown.Registrirana("може би"));
        Assert.Equal(0.20m, VatBreakdown.Deystvashta("може би", "0.20"));
    }

    [Fact]
    public void Nastroykata_se_zapisva_s_malki_bukvi()
    {
        Assert.Equal("true", VatBreakdown.ZaNastroyka(true));
        Assert.Equal("false", VatBreakdown.ZaNastroyka(false));
    }
}
