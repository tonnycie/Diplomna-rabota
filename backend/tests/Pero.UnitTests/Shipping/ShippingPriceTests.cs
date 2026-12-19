using Pero.Domain.Shipping;

namespace Pero.UnitTests.Shipping;

public class ShippingPriceTests
{
    [Fact]
    public void Pod_praga_se_plashta_palnata_cena()
    {
        var fakti = ShippingPrice.Smetni(2.50m, null, 50m, 30m);

        Assert.Equal(2.50m, fakti.Cena);
        Assert.False(fakti.Bezplatna);
    }

    [Fact]
    public void Nad_praga_e_bezplatna_i_pomni_palnata_cena()
    {
        // Макетът иска зачертана цена до „Безплатна“ — затова пълната цена се
        // връща, вместо да се забрави.
        var fakti = ShippingPrice.Smetni(2.50m, null, 50m, 80m);

        Assert.Equal(0m, fakti.Cena);
        Assert.Equal(2.50m, fakti.PalnaCena);
        Assert.True(fakti.Bezplatna);
        Assert.True(fakti.BezplatnaZaradiPraga);
    }

    [Fact]
    public void Suma_tochno_na_praga_e_dostignat_prag()
    {
        var fakti = ShippingPrice.Smetni(2.50m, null, 50m, 50m);

        Assert.True(fakti.Bezplatna);
    }

    [Fact]
    public void Svoyat_prag_bie_obshtiya()
    {
        // Метод със свой праг от 100 € не става безплатен на 60 €, дори
        // магазинът да обещава безплатна доставка над 50 €.
        var fakti = ShippingPrice.Smetni(5m, 100m, 50m, 60m);

        Assert.False(fakti.Bezplatna);
        Assert.Equal(5m, fakti.Cena);
    }

    [Fact]
    public void Svoy_prag_nula_znachi_vinagi_bezplatna()
    {
        var fakti = ShippingPrice.Smetni(5m, 0m, 50m, 1m);

        Assert.True(fakti.Bezplatna);
        Assert.True(fakti.BezplatnaZaradiPraga);
    }

    [Fact]
    public void Metod_s_nulewa_cena_e_bezplaten_bez_prag()
    {
        var fakti = ShippingPrice.Smetni(0m, null, 50m, 1m);

        Assert.True(fakti.Bezplatna);
        Assert.False(fakti.BezplatnaZaradiPraga);
        Assert.Equal(0m, fakti.PalnaCena);
    }

    [Fact]
    public void Obsht_prag_nula_znachi_nyama_prag_a_ne_vsichko_bezplatno()
    {
        var fakti = ShippingPrice.Smetni(2.50m, null, 0m, 1000m);

        Assert.False(fakti.Bezplatna);
        Assert.Equal(2.50m, fakti.Cena);
    }
}
