using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class ReadMoreTests
{
    [Fact]
    public void Tekstat_se_deli_na_markera()
    {
        var delene = ReadMore.Split("<p>едно</p><!--more--><ul><li>две</li></ul><p>три</p>");

        Assert.Equal("<p>едно</p>", delene.Visible);
        Assert.Equal("<ul><li>две</li></ul><p>три</p>", delene.Rest);
    }

    [Fact]
    public void Bez_marker_vsichko_se_vizhda()
    {
        var delene = ReadMore.Split("<p>едно</p><p>две</p>");

        Assert.Equal("<p>едно</p><p>две</p>", delene.Visible);
        Assert.Null(delene.Rest);
    }

    /// <summary>Бутон, който не показва нищо, е по-лош от липсващ.</summary>
    [Theory]
    [InlineData("<p>едно</p><!--more-->", "<p>едно</p>")]
    [InlineData("<p>едно</p><!--more--><p></p><hr />", "<p>едно</p><p></p><hr />")]
    [InlineData("<!--more--><p>едно</p>", "<p>едно</p>")]
    [InlineData("<p>&#160;</p><!--more--><p>едно</p>", "<p>&#160;</p><p>едно</p>")]
    public void Prazna_strana_maha_markera(string html, string vidimo)
    {
        var delene = ReadMore.Split(html);

        Assert.Equal(vidimo, delene.Visible);
        Assert.Null(delene.Rest);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<p></p>")]
    [InlineData("<p></p><!--more--><p></p>")]
    public void Bez_vidim_tekst_nyama_nishto(string? html)
    {
        var delene = ReadMore.Split(html);

        Assert.Equal(string.Empty, delene.Visible);
        Assert.Null(delene.Rest);
    }

    [Fact]
    public void Napisaniyat_na_raka_marker_e_tekst()
    {
        var html = "<p>едно &lt;!--more--&gt; две</p>";

        Assert.Equal(html, ReadMore.Split(html).Visible);
        Assert.Null(ReadMore.Split(html).Rest);
    }
}
