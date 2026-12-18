using Pero.Domain.Carts;

namespace Pero.UnitTests.Carts;

public class FreeShippingTests
{
    [Fact]
    public void Prag_nula_ne_pokazva_lenta()
    {
        var fakti = FreeShipping.Sastoyanie(suma: 120m, prag: 0m);

        Assert.False(fakti.Pokazva);
        Assert.False(fakti.Dostignat);
    }

    [Fact]
    public void Otricatelen_prag_se_chete_kato_lipsvasht()
    {
        var fakti = FreeShipping.Sastoyanie(suma: 10m, prag: -5m);

        Assert.False(fakti.Pokazva);
    }

    [Fact]
    public void Suma_tochno_na_praga_e_dostignat_prag()
    {
        // Ръбът, който е дефект в чужди магазини: при `>` вместо `>=`
        // поръчка за точно 50,00 € плаща доставка.
        var fakti = FreeShipping.Sastoyanie(suma: 50m, prag: 50m);

        Assert.True(fakti.Dostignat);
        Assert.Equal(0m, fakti.Ostatak);
        Assert.Equal(1m, fakti.Dyal);
    }

    [Fact]
    public void Nad_praga_ostatakat_ne_e_otricatelen()
    {
        var fakti = FreeShipping.Sastoyanie(suma: 300m, prag: 50m);

        Assert.True(fakti.Dostignat);
        Assert.Equal(0m, fakti.Ostatak);
        Assert.Equal(1m, fakti.Dyal);
    }

    [Fact]
    public void Pod_praga_ostatakat_e_razlikata()
    {
        var fakti = FreeShipping.Sastoyanie(suma: 19.43m, prag: 50m);

        Assert.True(fakti.Pokazva);
        Assert.False(fakti.Dostignat);
        Assert.Equal(30.57m, fakti.Ostatak);
    }

    [Fact]
    public void Prazna_kolichka_zapalva_lentata_na_nula()
    {
        var fakti = FreeShipping.Sastoyanie(suma: 0m, prag: 50m);

        Assert.True(fakti.Pokazva);
        Assert.Equal(50m, fakti.Ostatak);
        Assert.Equal(0m, fakti.Dyal);
    }

    [Fact]
    public void Dyalat_e_chislo_mezhdu_nula_i_edno()
    {
        var fakti = FreeShipping.Sastoyanie(suma: 25m, prag: 50m);

        Assert.Equal(0.5m, fakti.Dyal);
    }

    [Fact]
    public void Lipsvashta_nastroyka_vrashta_praga_po_podrazbirane()
    {
        Assert.Equal(FreeShipping.PragPoPodrazbirane, FreeShipping.OtNastroyka(null));
        Assert.Equal(FreeShipping.PragPoPodrazbirane, FreeShipping.OtNastroyka("   "));
    }

    [Fact]
    public void Nechetima_nastroyka_vrashta_praga_po_podrazbirane()
    {
        // Печатна грешка в полето не бива да изключи лентата мълчаливо.
        Assert.Equal(FreeShipping.PragPoPodrazbirane, FreeShipping.OtNastroyka("petdeset"));
        Assert.Equal(FreeShipping.PragPoPodrazbirane, FreeShipping.OtNastroyka("-12"));
    }

    [Fact]
    public void Izrichna_nula_izklyuchva_praga()
    {
        // Това е начинът прагът да се махне нарочно — и единственият.
        Assert.Equal(0m, FreeShipping.OtNastroyka("0"));
    }

    [Fact]
    public void Nastroykata_se_chete_s_tochka_nezavisimo_ot_ezika()
    {
        Assert.Equal(49.90m, FreeShipping.OtNastroyka("49.90"));
    }
}
