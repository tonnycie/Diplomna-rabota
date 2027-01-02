using Pero.Domain.Blog;

namespace Pero.UnitTests.Blog;

/// <summary>Откъсът в списъка със статии: до „Прочети повече“ или първите 200 знака.</summary>
public class BlogExcerptTests
{
    [Fact]
    public void Do_markera()
    {
        var html = "<p>Първо <strong>изречение</strong>.</p><p>Второ.</p><!--more--><p>Скрито.</p>";

        Assert.Equal("Първо изречение. Второ.", BlogExcerpt.Ot(html));
    }

    [Fact]
    public void Bez_marker_kratkiyat_tekst_e_tsyal() =>
        Assert.Equal("Кратък текст.", BlogExcerpt.Ot("<p>Кратък текст.</p>"));

    [Fact]
    public void Bez_marker_dalgiyat_se_otryazva_na_tsyala_duma()
    {
        var dumi = string.Join(' ', Enumerable.Repeat("перодръжка", 30));

        var otkas = BlogExcerpt.Ot($"<p>{dumi}</p>");

        Assert.EndsWith("…", otkas, StringComparison.Ordinal);
        Assert.True(otkas.Length <= 201);

        // Без многоточието: само цели думи.
        var bez = otkas[..^1];

        Assert.All(bez.Split(' '), duma => Assert.Equal("перодръжка", duma));
    }

    [Fact]
    public void Dalga_duma_bez_interval_se_reze_tvardo()
    {
        var otkas = BlogExcerpt.Ot("<p>" + new string('я', 300) + "</p>");

        Assert.Equal(new string('я', 200) + "…", otkas);
    }

    [Fact]
    public void Marker_bez_tekst_predi_nego_vzima_nachaloto()
    {
        var html = "<!--more--><p>Текстът е след маркера.</p>";

        Assert.Equal("Текстът е след маркера.", BlogExcerpt.Ot(html));
    }

    [Fact]
    public void Tochno_200_znaka_ostavat_bez_mnogotochie()
    {
        var tekst = new string('а', 200);

        Assert.Equal(tekst, BlogExcerpt.Ot($"<p>{tekst}</p>"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<p></p>")]
    public void Prazno_e_prazen_niz(string? html) =>
        Assert.Equal(string.Empty, BlogExcerpt.Ot(html));

    [Fact]
    public void Znatsite_sa_dekodirani() =>
        Assert.Equal("Перо & мастило <3", BlogExcerpt.Ot("<p>Перо &amp; мастило &lt;3</p>"));
}
