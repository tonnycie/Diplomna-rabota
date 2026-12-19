using Pero.Domain.Carts;

namespace Pero.UnitTests.Carts;

public class CartLimitsTests
{
    [Fact]
    public void Minimumat_e_edno_a_ne_nula()
    {
        // Нула не е количество, а премахване — и се прави с премахване, за да
        // не зависи изчезването на ред от това дали полето е изчистено нарочно.
        Assert.Equal(1, CartLimits.MinimumKolichestvoNaRed);
    }

    [Fact]
    public void Tavanite_sa_po_golemi_ot_pragovete()
    {
        Assert.True(CartLimits.MaksimumKolichestvoNaRed > CartLimits.MinimumKolichestvoNaRed);
        Assert.True(CartLimits.MaksimumRedove > 0);
    }

    [Fact]
    public void Zhivotat_na_gost_e_dostatachen_za_podaracha()
    {
        // Писалка за подарък се избира в няколко сесии през седмици. Срок под
        // месец троши точно този случай.
        Assert.True(CartLimits.DniZhivotNaGost >= 30);
    }

    [Fact]
    public void Imeto_na_biskvitkata_nosi_prefiksa_na_magazina()
    {
        // Чуждо име („cart“) се бие с друга бисквитка на същия домейн в
        // развойна среда, където витрината и панелът делят localhost.
        Assert.StartsWith("pero_", CartLimits.ImeNaBiskvitka);
    }
}
