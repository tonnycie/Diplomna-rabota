using Pero.Domain.Common;

namespace Pero.UnitTests.Common;

public class HtmlTextTests
{
    [Theory]
    [InlineData("<p>едно</p><p>две</p>", "едно две")]
    [InlineData("ед<strong>но</strong>", "едно")]
    [InlineData("<p>едно<br />две</p>", "едно две")]
    [InlineData("<p>едно</p><!--more--><p>две</p>", "едно две")]
    [InlineData("<p>едно</p><hr /><p>две</p>", "едно две")]
    [InlineData("<ul><li>едно<ul><li>две</li></ul></li><li>три</li></ul>", "едно две три")]
    [InlineData("<h2>Заглавие</h2>\n<blockquote><p>цитат</p></blockquote>", "Заглавие цитат")]
    [InlineData("<p>Parker &amp; Waterman &lt;3 &#171;перо&#187;</p>", "Parker & Waterman <3 «перо»")]
    [InlineData("<p>а &amp;lt; б</p>", "а &lt; б")]
    [InlineData("<p>а  \n б&#160;в</p>", "а б в")]
    [InlineData("<a href=\"/x?a=1&amp;b=2\">връз</a>ка", "връзка")]
    [InlineData("чист текст", "чист текст")]
    public void Vidimiyat_tekst(string html, string ochakvano) =>
        Assert.Equal(ochakvano, HtmlText.Plain(html));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("<p></p>")]
    [InlineData("<p>&#160;</p><p><br /></p>")]
    [InlineData("<hr />")]
    [InlineData("<!--more-->")]
    [InlineData("<ul><li><p></p></li></ul>")]
    public void Bez_vidim_tekst_e_prazen_niz(string? html) =>
        Assert.Equal(string.Empty, HtmlText.Plain(html));
}
