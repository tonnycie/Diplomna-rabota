using Pero.Domain.Seo;

namespace Pero.UnitTests.Seo;

public class CanonicalUrlTests
{
    private static KeyValuePair<string, string?>[] Zapitvane(params (string Klyuch, string? Stoynost)[] dvoyki) =>
        dvoyki.Select(dvoyka => new KeyValuePair<string, string?>(dvoyka.Klyuch, dvoyka.Stoynost)).ToArray();

    [Fact]
    public void Bez_parametri_adresat_e_samiyat_pat()
    {
        Assert.Equal("/kategoriya/pisalki", CanonicalUrl.Pat("/kategoriya/pisalki", Zapitvane()));
    }

    [Fact]
    public void Filtrite_i_podredbata_padat()
    {
        var pat = CanonicalUrl.Pat(
            "/kategoriya/pisalki",
            Zapitvane(("marka", "parker"), ("sort", "price"), ("pero", "f")));

        Assert.Equal("/kategoriya/pisalki", pat);
    }

    [Fact]
    public void Stranicata_ostava_v_adresa()
    {
        // Google: „Не насочвай каноническия адрес на всяка страница към
        // първата.“ Това е най-често допусканата грешка при странирането.
        var pat = CanonicalUrl.Pat("/kategoriya/pisalki", Zapitvane(("page", "3")));

        Assert.Equal("/kategoriya/pisalki?page=3", pat);
    }

    [Fact]
    public void Parvata_stranica_e_bez_parametar()
    {
        // Два адреса за една и съща страница са точно онова, което каноничният
        // адрес съществува да предотврати.
        Assert.Equal("/kategoriya/pisalki", CanonicalUrl.Pat("/kategoriya/pisalki", Zapitvane(("page", "1"))));
    }

    [Fact]
    public void Nerazbiraema_stranica_se_chete_kato_parva()
    {
        Assert.Equal("/kategoriya/pisalki", CanonicalUrl.Pat("/kategoriya/pisalki", Zapitvane(("page", "abc"))));
        Assert.Equal("/kategoriya/pisalki", CanonicalUrl.Pat("/kategoriya/pisalki", Zapitvane(("page", "-2"))));
    }

    [Fact]
    public void Stranicata_ostava_i_pri_filtar()
    {
        var pat = CanonicalUrl.Pat("/kategoriya/pisalki", Zapitvane(("marka", "parker"), ("page", "2")));

        Assert.Equal("/kategoriya/pisalki?page=2", pat);
    }

    [Fact]
    public void Patyat_se_normalizira()
    {
        Assert.Equal("/kategoriya/pisalki", CanonicalUrl.Pat("/kategoriya/pisalki/", Zapitvane()));
        Assert.Equal("/kategoriya/pisalki", CanonicalUrl.Pat("//kategoriya//pisalki", Zapitvane()));
        Assert.Equal("/", CanonicalUrl.Pat("/", Zapitvane()));
        Assert.Equal("/", CanonicalUrl.Pat("", Zapitvane()));
    }

    [Fact]
    public void Palniyat_adres_slepva_proizhoda()
    {
        var adres = CanonicalUrl.Palen("https://pero.bg", "/produkt/sonnet", Zapitvane());

        Assert.Equal("https://pero.bg/produkt/sonnet", adres);
    }

    [Fact]
    public void Proizhod_s_chertichka_v_kraya_ne_pravi_dvoyna()
    {
        var adres = CanonicalUrl.Palen("https://pero.bg/", "/produkt/sonnet", Zapitvane());

        Assert.Equal("https://pero.bg/produkt/sonnet", adres);
    }

    [Fact]
    public void Filtriran_poznava_parametrite()
    {
        Assert.False(CanonicalUrl.Filtriran(Zapitvane()));
        Assert.False(CanonicalUrl.Filtriran(Zapitvane(("page", "2"))));
        Assert.True(CanonicalUrl.Filtriran(Zapitvane(("marka", "parker"))));
        Assert.True(CanonicalUrl.Filtriran(Zapitvane(("sort", "price"))));

        // Празен параметър не е филтър: „?marka=“ идва от форма, не от избор.
        Assert.False(CanonicalUrl.Filtriran(Zapitvane(("marka", ""))));
    }
}
