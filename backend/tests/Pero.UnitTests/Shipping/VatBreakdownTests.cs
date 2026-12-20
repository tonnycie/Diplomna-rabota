using Pero.Domain.Shipping;

namespace Pero.UnitTests.Shipping;

public class VatBreakdownTests
{
    /// <summary>
    /// Критерий 11: основа + данък дава ТОЧНО общата сума, за десет различни
    /// суми. Това е единственото твърдение, което пази фактурата от остатък
    /// от закръгляне.
    /// </summary>
    [Theory]
    [InlineData(0.01)]
    [InlineData(0.03)]
    [InlineData(1.00)]
    [InlineData(9.99)]
    [InlineData(12.34)]
    [InlineData(100.00)]
    [InlineData(139.90)]
    [InlineData(279.80)]
    [InlineData(424.00)]
    [InlineData(1420.00)]
    public void Osnova_plyus_danak_dava_tochno_sumata(decimal suma)
    {
        var fakti = VatBreakdown.Ot(suma, 0.20m);

        Assert.Equal(suma, fakti.SBezDanak + fakti.Danak);
        Assert.Equal(suma, fakti.SDanak);
    }

    [Fact]
    public void Pri_dvadeset_procenta_osnovata_e_pet_shesti()
    {
        var fakti = VatBreakdown.Ot(120m, 0.20m);

        Assert.Equal(100m, fakti.SBezDanak);
        Assert.Equal(20m, fakti.Danak);
    }

    [Fact]
    public void Stavka_nula_znachi_bez_danak()
    {
        var fakti = VatBreakdown.Ot(100m, 0m);

        Assert.Equal(100m, fakti.SBezDanak);
        Assert.Equal(0m, fakti.Danak);
    }

    /// <summary>
    /// Решение Р112: данъкът се смята от ОБЩАТА сума, не ред по ред. Този тест
    /// показва разминаването, за да не се върне някой към сбора по редове.
    /// </summary>
    [Fact]
    public void Danakat_varhu_sbora_se_razminava_sas_sbora_na_danacite()
    {
        decimal[] redove = [0.03m, 0.03m, 0.03m];
        var obshto = redove.Sum();

        var otObshtoto = VatBreakdown.Ot(obshto, 0.20m);
        var poRedove = redove.Sum(red => VatBreakdown.Ot(red, 0.20m).Danak);

        Assert.Equal(0.09m, obshto);
        Assert.NotEqual(poRedove, otObshtoto.Danak);
    }

    [Fact]
    public void Lipsvashta_nastroyka_vrashta_stavkata_po_podrazbirane()
    {
        Assert.Equal(VatBreakdown.StavkaPoPodrazbirane, VatBreakdown.OtNastroyka(null));
        Assert.Equal(VatBreakdown.StavkaPoPodrazbirane, VatBreakdown.OtNastroyka("   "));
    }

    [Fact]
    public void Dvadeset_vmesto_nula_dve_se_otkazva()
    {
        // „20“ вместо „0.20“ е най-вероятната печатна грешка в това поле и
        // най-скъпата: данък над сто процента.
        Assert.Equal(VatBreakdown.StavkaPoPodrazbirane, VatBreakdown.OtNastroyka("20"));
        Assert.False(VatBreakdown.Validna(20m));
    }

    [Fact]
    public void Izrichna_nula_se_uvazhava()
    {
        Assert.Equal(0m, VatBreakdown.OtNastroyka("0"));
        Assert.True(VatBreakdown.Validna(0m));
    }

    [Fact]
    public void Devet_procenta_se_cheteat()
    {
        Assert.Equal(0.09m, VatBreakdown.OtNastroyka("0.09"));
    }
}
