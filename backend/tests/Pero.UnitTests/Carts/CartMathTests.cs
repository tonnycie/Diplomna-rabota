using Pero.Domain.Carts;

namespace Pero.UnitTests.Carts;

public class CartMathTests
{
    private static CartLineFacts Red(int kolichestvo, decimal edinichna, bool dostapen = true) =>
        new(kolichestvo, edinichna, dostapen);

    [Fact]
    public void Prazna_kolichka_e_nula_po_vsichko()
    {
        var sumi = CartMath.Sumi([]);

        Assert.Equal(0m, sumi.MezhdinnaSuma);
        Assert.Equal(0, sumi.BroyArtikuli);
        Assert.Equal(0, sumi.BroyRedove);
        Assert.False(sumi.ImaNedostapni);
    }

    [Fact]
    public void Mezhdinnata_suma_e_sbor_ot_edinichna_po_kolichestvo()
    {
        var sumi = CartMath.Sumi([Red(2, 139.90m), Red(1, 12.50m)]);

        Assert.Equal(292.30m, sumi.MezhdinnaSuma);
    }

    [Fact]
    public void Broyat_artikuli_sabira_kolichestvata_a_ne_redovete()
    {
        var sumi = CartMath.Sumi([Red(3, 10m), Red(4, 10m)]);

        Assert.Equal(7, sumi.BroyArtikuli);
        Assert.Equal(2, sumi.BroyRedove);
    }

    [Fact]
    public void Nedostapen_red_ne_vliza_v_sumata()
    {
        // Решение Р104: редът се вижда, защото човекът помни, че го е сложил —
        // но сума, която го включва, обещава покупка, която не може да стане.
        var sumi = CartMath.Sumi([Red(1, 100m), Red(1, 50m, dostapen: false)]);

        Assert.Equal(100m, sumi.MezhdinnaSuma);
        Assert.True(sumi.ImaNedostapni);
    }

    [Fact]
    public void Nedostapen_red_vliza_v_broya_artikuli()
    {
        // Числото върху иконата брои какво има в количката, не какво се плаща:
        // ред, който се вижда и не е преброен, прави брояча да лъже.
        var sumi = CartMath.Sumi([Red(2, 100m, dostapen: false)]);

        Assert.Equal(2, sumi.BroyArtikuli);
        Assert.Equal(0m, sumi.MezhdinnaSuma);
    }

    [Fact]
    public void Kolichka_samo_s_nedostapni_redove_e_s_nuleva_suma_i_s_preduprezhdenie()
    {
        var sumi = CartMath.Sumi([Red(1, 100m, dostapen: false), Red(1, 20m, dostapen: false)]);

        Assert.Equal(0m, sumi.MezhdinnaSuma);
        Assert.Equal(2, sumi.BroyRedove);
        Assert.True(sumi.ImaNedostapni);
    }

    [Fact]
    public void Edinichnata_cena_sabira_graviraneto()
    {
        Assert.Equal(154.90m, CartMath.EdinichnaCena(139.90m, 15m));
    }

    [Fact]
    public void Edinichnata_cena_bez_gravirane_e_cenata_na_varianta()
    {
        Assert.Equal(139.90m, CartMath.EdinichnaCena(139.90m, null));
    }

    [Fact]
    public void Zakraglyaneto_e_ot_nulata_a_ne_kam_chetnoto()
    {
        // Същото правило като в `Money`: половин стотинка се закръгля нагоре,
        // защото „към четното“ дава 0,12 за 0,125 — невярно в търговията.
        Assert.Equal(0.13m, CartMath.EdinichnaCena(0.125m, null));
    }
}
