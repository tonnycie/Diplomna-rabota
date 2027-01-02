using System.Globalization;
using Pero.Domain.Blog;

namespace Pero.UnitTests.Blog;

/// <summary>
/// Показването в магазина (1.4): същият готов HTML за сървърната страница и за
/// React, със съдържанието на статията.
/// </summary>
public class BlogContentTests
{
    private static readonly Guid Pisalka = Guid.Parse("0195f5a0-1c2d-7e3f-8a9b-0c1d2e3f4a5d");
    private static readonly Guid Skrita = Guid.Parse("0195f5a0-1c2d-7e3f-8a9b-0c1d2e3f4a5e");
    private static readonly Guid Snimka = Guid.Parse("0195f5a0-1c2d-7e3f-8a9b-0c1d2e3f4a5f");

    private static readonly CultureInfo Bg = CultureInfo.GetCultureInfo("bg-BG");

    private static BlogProductCard Karta(
        Guid id,
        string ime = "Писалка Атлас",
        decimal? cena = 49m,
        bool nalichen = true,
        bool diapazon = false,
        Guid? snimka = null) =>
        new(id, ime, "/produkt/pisalka-atlas", snimka, null, cena, cena is null ? null : cena * 1.95583m, diapazon, nalichen);

    private static IReadOnlyDictionary<Guid, BlogProductCard> Karti(params BlogProductCard[] karti) =>
        karti.ToDictionary(karta => karta.Id);

    private static string Blok(Guid id) => $"<div class=\"produkt-blok\" data-produkt=\"{id:D}\"></div>";

    [Fact]
    public void Produktite_v_reda_si_vseki_vednazh()
    {
        var html = Blok(Skrita) + "<p>а</p><div class=\"kolona\">" + Blok(Pisalka) + "</div>" + Blok(Skrita);

        Assert.Equal([Skrita, Pisalka], BlogContent.Produkti(html));
        Assert.Empty(BlogContent.Produkti("<p>Без продукти.</p>"));
        Assert.Empty(BlogContent.Produkti(null));
    }

    [Fact]
    public void Prochetipoveche_se_maha() =>
        Assert.Equal(
            "<p>а</p><p>б</p>",
            BlogContent.ZaMagazina("<p>а</p><!--more--><p>б</p>", Karti()).Html);

    [Fact]
    public void Produktat_stava_vrazka_sas_snimka_ime_i_tsena()
    {
        var karta = Karta(Pisalka, cena: 1234.5m, snimka: Snimka);

        var html = BlogContent.ZaMagazina(Blok(Pisalka), Karti(karta)).Html;

        var cena = $"{1234.5m.ToString("N2", Bg)} € ({(1234.5m * 1.95583m).ToString("N2", Bg)} лв.)";

        Assert.StartsWith("<div class=\"produkt-blok\"><a class=\"produkt-blok__karta\" href=\"/produkt/pisalka-atlas\">", html, StringComparison.Ordinal);
        Assert.Contains($"<img src=\"/media/{Snimka:D}/card\" alt=\"Писалка Атлас\" loading=\"lazy\" width=\"400\" height=\"400\" />", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"produkt-blok__ime\">Писалка Атлас</span>", html, StringComparison.Ordinal);
        Assert.Contains($"<span class=\"produkt-blok__cena\">{System.Net.WebUtility.HtmlEncode(cena)}</span>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Изчерпан", html, StringComparison.Ordinal);
        Assert.EndsWith("</a></div>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Diapazonat_i_izcherpaniyat_sa_kato_v_kartite_na_magazina()
    {
        var html = BlogContent.ZaMagazina(
            Blok(Pisalka), Karti(Karta(Pisalka, nalichen: false, diapazon: true))).Html;

        Assert.Contains("<span class=\"produkt-blok__cena\">от ", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"produkt-blok__izcherpan\">Изчерпан</span>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Produkt_bez_karta_se_maha_tsyal()
    {
        var html = BlogContent.ZaMagazina(
            "<p>а</p>" + Blok(Skrita) + "<div class=\"kolona\">" + Blok(Skrita) + "<p>б</p></div>",
            Karti(Karta(Pisalka))).Html;

        Assert.Equal("<p>а</p><div class=\"kolona\"><p>б</p></div>", html);
    }

    [Fact]
    public void Tsenata_e_tekushtata_ot_kartata()
    {
        var predi = BlogContent.ZaMagazina(Blok(Pisalka), Karti(Karta(Pisalka, cena: 49m))).Html;
        var sled = BlogContent.ZaMagazina(Blok(Pisalka), Karti(Karta(Pisalka, cena: 39m))).Html;

        Assert.Contains(49m.ToString("N2", Bg), predi, StringComparison.Ordinal);
        Assert.Contains(39m.ToString("N2", Bg), sled, StringComparison.Ordinal);
    }

    [Fact]
    public void Imeto_s_ugalna_skoba_ne_chupi_stranitsata()
    {
        var html = BlogContent.ZaMagazina(
            Blok(Pisalka), Karti(Karta(Pisalka, ime: "Перо <script>alert(1)</script> & \"x\""))).Html;

        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.Contains("Перо &lt;script&gt;alert(1)&lt;/script&gt; &amp; &quot;x&quot;", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Videoto_poluchava_vrazka_predi_nadpisa()
    {
        var html = BlogContent.ZaMagazina(
            "<figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"><figcaption>Как се пълни</figcaption></figure>"
            + "<figure class=\"video\" data-video=\"vimeo:76979871\"></figure>",
            Karti()).Html;

        Assert.Equal(
            "<figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\">"
            + "<a class=\"video__pusni\" href=\"https://www.youtube.com/watch?v=dQw4w9WgXcQ\" target=\"_blank\" rel=\"nofollow noopener\">Пусни видеото в YouTube</a>"
            + "<figcaption>Как се пълни</figcaption></figure>"
            + "<figure class=\"video\" data-video=\"vimeo:76979871\">"
            + "<a class=\"video__pusni\" href=\"https://vimeo.com/76979871\" target=\"_blank\" rel=\"nofollow noopener\">Пусни видеото във Vimeo</a>"
            + "</figure>",
            html);
    }

    [Fact]
    public void Zaglaviyata_2_i_3_poluchavat_id_i_sa_sadarzhanieto()
    {
        var rezultat = BlogContent.ZaMagazina(
            "<h2>Как се избира перо</h2><p>а</p><h3 style=\"text-align: center;\">Размер <em>F</em></h3>"
            + "<h4>Не влиза</h4><h2>Как се избира перо</h2><h2>Как се избира перо</h2>",
            Karti());

        Assert.Equal(
            "<h2 id=\"r-kak-se-izbira-pero\">Как се избира перо</h2><p>а</p>"
            + "<h3 id=\"r-razmer-f\" style=\"text-align: center;\">Размер <em>F</em></h3>"
            + "<h4>Не влиза</h4>"
            + "<h2 id=\"r-kak-se-izbira-pero-2\">Как се избира перо</h2>"
            + "<h2 id=\"r-kak-se-izbira-pero-3\">Как се избира перо</h2>",
            rezultat.Html);

        Assert.Equal(
            [
                new BlogHeading("r-kak-se-izbira-pero", "Как се избира перо", 2),
                new BlogHeading("r-razmer-f", "Размер F", 3),
                new BlogHeading("r-kak-se-izbira-pero-2", "Как се избира перо", 2),
                new BlogHeading("r-kak-se-izbira-pero-3", "Как се избира перо", 2),
            ],
            rezultat.Contents);
    }

    [Fact]
    public void Zaglavie_bez_bukvi_pak_ima_id()
    {
        var rezultat = BlogContent.ZaMagazina("<h2>!!!</h2><h2>???</h2>", Karti());

        Assert.Equal(["r-zaglavie", "r-zaglavie-2"], rezultat.Contents.Select(red => red.Id));
    }

    [Fact]
    public void Prazno_e_prazno()
    {
        var rezultat = BlogContent.ZaMagazina(null, Karti());

        Assert.Equal(string.Empty, rezultat.Html);
        Assert.Empty(rezultat.Contents);
    }
}
