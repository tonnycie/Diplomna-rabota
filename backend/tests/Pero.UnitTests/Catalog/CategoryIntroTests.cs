using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class CategoryIntroTests
{
    /// <summary>
    /// Най-тежката находка на проучването: 336 px текст над филтрите. Горе
    /// влизат най-много две изречения, останалото пада под списъка.
    /// </summary>
    [Fact]
    public void Gore_vlizat_nay_mnogo_dve_izrecheniya()
    {
        const string tekst = "Първо. Второ. Трето. Четвърто.";

        Assert.Equal("Първо. Второ.", CategoryIntro.Intro(tekst));
        Assert.Equal("Трето. Четвърто.", CategoryIntro.Below(tekst));
    }

    [Fact]
    public void Kratak_tekst_vliza_cyal_gore_i_nishto_ne_ostava_dolu()
    {
        const string tekst = "Класически писалки с перо.";

        Assert.Equal(tekst, CategoryIntro.Intro(tekst));
        Assert.Equal(string.Empty, CategoryIntro.Below(tekst));
    }

    [Fact]
    public void Prazen_tekst_dava_prazno_i_gore_i_dolu()
    {
        Assert.Equal(string.Empty, CategoryIntro.Intro(null));
        Assert.Equal(string.Empty, CategoryIntro.Intro("   "));
        Assert.Equal(string.Empty, CategoryIntro.Below(null));
    }

    [Fact]
    public void Vaprositelen_i_udivitelen_znak_sashto_svarshvat_izrechenie()
    {
        const string tekst = "Коя писалка? Тази! А ето и трета.";

        Assert.Equal("Коя писалка? Тази!", CategoryIntro.Intro(tekst));
        Assert.Equal("А ето и трета.", CategoryIntro.Below(tekst));
    }

    /// <summary>
    /// „1.5“ не е край на изречение: след точката няма бял знак.
    /// </summary>
    [Fact]
    public void Chislo_s_tochka_ne_razdelya()
    {
        const string tekst = "Дебелина 1.5 мм и нищо повече.";

        Assert.Equal(tekst, CategoryIntro.Intro(tekst));
    }

    /// <summary>
    /// „гр.“ е съкращение, не край: до три знака преди точката и без цифри.
    /// </summary>
    [Fact]
    public void Sakrashtenie_ne_razdelya()
    {
        const string tekst = "Магазинът е в гр. София. Второ изречение. Трето.";

        Assert.Equal("Магазинът е в гр. София. Второ изречение.", CategoryIntro.Intro(tekst));
        Assert.Equal("Трето.", CategoryIntro.Below(tekst));
    }

    [Fact]
    public void Tekst_bez_tochka_v_kraya_ne_se_gubi()
    {
        Assert.Equal("Без точка", CategoryIntro.Intro("Без точка"));
    }

    [Fact]
    public void Nito_edna_duma_ne_izchezva_mezhdu_gore_i_dolu()
    {
        const string tekst = "Едно. Две. Три. Четири. Пет.";

        var sabrano = (CategoryIntro.Intro(tekst) + " " + CategoryIntro.Below(tekst)).Trim();

        Assert.Equal(tekst, sabrano);
    }
}
