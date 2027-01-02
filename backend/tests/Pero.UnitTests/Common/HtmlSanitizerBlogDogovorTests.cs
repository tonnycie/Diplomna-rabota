using Pero.Domain.Blog;
using Pero.Domain.Common;

namespace Pero.UnitTests.Common;

/// <summary>
/// Договорът между редактора на блога и сървъра (1.3, Р196): каквото редакторът
/// на статията произвежда, `CleanBlog` го пази, буква по буква. Всеки ред е
/// един блок. Лявата страна е изходът на редактора, дясната — записът в базата.
/// </summary>
public class HtmlSanitizerBlogDogovorTests
{
    private const string Snimka = "/media/0195f5a0-1c2d-7e3f-8a9b-0c1d2e3f4a5b/gallery";
    private const string Snimka2 = "/media/0195f5a0-1c2d-7e3f-8a9b-0c1d2e3f4a5c/gallery";
    private const string Snimka3 = "/media/0195f5a0-1c2d-7e3f-8a9b-0c1d2e3f4a5e/gallery";
    private const string Produkt = "0195f5a0-1c2d-7e3f-8a9b-0c1d2e3f4a5d";

    public static TheoryData<string, string> Dogovorat => new()
    {
        // Всеки ред от таблицата на 1.3, какъвто е записът.
        {
            "<div class=\"koloni koloni--33-66\"><div class=\"kolona\"><p>Ляво</p></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            "<div class=\"koloni koloni--33-66\"><div class=\"kolona\"><p>Ляво</p></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        {
            $"<figure class=\"snimka\"><img src=\"{Snimka}\" alt=\"Писалка\" /><figcaption>Перото отблизо</figcaption></figure>",
            $"<figure class=\"snimka\"><img src=\"{Snimka}\" alt=\"Писалка\" /><figcaption>Перото отблизо</figcaption></figure>"
        },
        { $"<img src=\"{Snimka}\" alt=\"Писалка\" />", $"<img src=\"{Snimka}\" alt=\"Писалка\" />" },
        {
            $"<div class=\"galeriya\"><img src=\"{Snimka}\" alt=\"а\" /><img src=\"{Snimka2}\" alt=\"б\" /></div>",
            $"<div class=\"galeriya\"><img src=\"{Snimka}\" alt=\"а\" /><img src=\"{Snimka2}\" alt=\"б\" /></div>"
        },
        {
            "<figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"><figcaption>Как се пълни писалка</figcaption></figure>",
            "<figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"><figcaption>Как се пълни писалка</figcaption></figure>"
        },
        {
            "<figure class=\"video\" data-video=\"vimeo:76979871\"></figure>",
            "<figure class=\"video\" data-video=\"vimeo:76979871\"></figure>"
        },
        {
            "<p class=\"buton\"><a href=\"/kategoriya/pisalki\">Виж писалките</a></p>",
            "<p class=\"buton\"><a href=\"/kategoriya/pisalki\">Виж писалките</a></p>"
        },
        {
            "<p class=\"buton\"><a href=\"https://pero.bg/x\">Навън</a></p>",
            "<p class=\"buton\"><a href=\"https://pero.bg/x\" rel=\"nofollow noopener\">Навън</a></p>"
        },
        {
            $"<div class=\"produkt-blok\" data-produkt=\"{Produkt}\"></div>",
            $"<div class=\"produkt-blok\" data-produkt=\"{Produkt}\"></div>"
        },

        // Петте разпределения.
        { Koloni("50-50", 2), Koloni("50-50", 2) },
        { Koloni("33-66", 2), Koloni("33-66", 2) },
        { Koloni("66-33", 2), Koloni("66-33", 2) },
        { Koloni("33-33-33", 3), Koloni("33-33-33", 3) },
        { Koloni("25-50-25", 3), Koloni("25-50-25", 3) },

        // Блок в колона: снимка с надпис, цитат, заглавие, списък, бутон, продукт,
        // видео и галерия — в колоната влиза всичко без колоните и маркера.
        {
            "<div class=\"koloni koloni--33-66\">"
            + $"<div class=\"kolona\"><figure class=\"snimka\"><img src=\"{Snimka}\" alt=\"а\" /><figcaption>б</figcaption></figure></div>"
            + "<div class=\"kolona\"><blockquote><p>Цитат</p></blockquote><h3>Заглавие</h3><ul><li><p>точка</p></li></ul><p>Текст</p></div>"
            + "</div>",
            "<div class=\"koloni koloni--33-66\">"
            + $"<div class=\"kolona\"><figure class=\"snimka\"><img src=\"{Snimka}\" alt=\"а\" /><figcaption>б</figcaption></figure></div>"
            + "<div class=\"kolona\"><blockquote><p>Цитат</p></blockquote><h3>Заглавие</h3><ul><li><p>точка</p></li></ul><p>Текст</p></div>"
            + "</div>"
        },
        {
            "<div class=\"koloni koloni--50-50\">"
            + $"<div class=\"kolona\"><p class=\"buton\"><a href=\"/blog\">Още</a></p><div class=\"produkt-blok\" data-produkt=\"{Produkt}\"></div></div>"
            + $"<div class=\"kolona\"><figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"></figure><div class=\"galeriya\"><img src=\"{Snimka}\" alt=\"\" /><img src=\"{Snimka2}\" alt=\"\" /></div><img src=\"{Snimka}\" alt=\"в\" /><hr /></div>"
            + "</div>",
            "<div class=\"koloni koloni--50-50\">"
            + $"<div class=\"kolona\"><p class=\"buton\"><a href=\"/blog\">Още</a></p><div class=\"produkt-blok\" data-produkt=\"{Produkt}\"></div></div>"
            + $"<div class=\"kolona\"><figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"></figure><div class=\"galeriya\"><img src=\"{Snimka}\" alt=\"\" /><img src=\"{Snimka2}\" alt=\"\" /></div><img src=\"{Snimka}\" alt=\"в\" /><hr /></div>"
            + "</div>"
        },

        // Форматирането на продукта важи и тук.
        {
            "<h2 style=\"text-align: center;\">Заглавие</h2><p style=\"padding-left: 40px;\">Текст с <span style=\"color: #6b2f38;\">цвят</span></p><!--more--><p>Още</p>",
            "<h2 style=\"text-align: center;\">Заглавие</h2><p style=\"padding-left: 40px;\">Текст с <span style=\"color: #6b2f38;\">цвят</span></p><!--more--><p>Още</p>"
        },
        { "<h6>Шесто</h6>", "<h6>Шесто</h6>" },
        { "", "" },
    };

    private static string Koloni(string razpredelenie, int broy) =>
        $"<div class=\"koloni koloni--{razpredelenie}\">"
        + string.Concat(Enumerable.Range(1, broy).Select(nomer => $"<div class=\"kolona\"><p>{nomer}</p></div>"))
        + "</div>";

    [Theory]
    [MemberData(nameof(Dogovorat))]
    public void Vsichko_ot_redaktora_ostava(string otRedaktora, string vBazata) =>
        Assert.Equal(vBazata, HtmlSanitizer.CleanBlog(otRedaktora));

    [Theory]
    [MemberData(nameof(Dogovorat))]
    public void Povtornoto_chistene_ne_promenya_nishto(string otRedaktora, string vBazata) =>
        Assert.Equal(vBazata, HtmlSanitizer.CleanBlog(HtmlSanitizer.CleanBlog(otRedaktora)));

    /// <summary>
    /// Изходът на редактора на статията, какъвто го праща страницата (3.4): записан
    /// от пробата в браузъра (всеки блок сам и в колона, петте разпределения),
    /// дясната страна е отговорът на сървъра. Разликите с лявата са само тези от
    /// продукта: празните елементи с `/>` и `rel` на чуждата връзка.
    /// </summary>
    public static TheoryData<string, string> IzhodatNaRedaktora => new()
    {
        // абзац
        {
            $"<p>Абзац с <strong>удебелено</strong>, <em>курсив</em> и <a href=\"/kategoriya/pisalki\">връзка</a>.</p>",
            $"<p>Абзац с <strong>удебелено</strong>, <em>курсив</em> и <a href=\"/kategoriya/pisalki\">връзка</a>.</p>"
        },
        // заглавие 2
        {
            $"<h2>Заглавие две</h2>",
            $"<h2>Заглавие две</h2>"
        },
        // заглавие 3
        {
            $"<h3>Заглавие три</h3>",
            $"<h3>Заглавие три</h3>"
        },
        // заглавие 4
        {
            $"<h4>Заглавие четири</h4>",
            $"<h4>Заглавие четири</h4>"
        },
        // заглавие 5
        {
            $"<h5>Заглавие пет</h5>",
            $"<h5>Заглавие пет</h5>"
        },
        // заглавие 6
        {
            $"<h6>Заглавие шест</h6>",
            $"<h6>Заглавие шест</h6>"
        },
        // списък
        {
            $"<ul><li><p>Едно</p></li><li><p>Две</p></li></ul>",
            $"<ul><li><p>Едно</p></li><li><p>Две</p></li></ul>"
        },
        // номериран списък
        {
            $"<ol><li><p>Едно</p></li><li><p>Две</p></li></ol>",
            $"<ol><li><p>Едно</p></li><li><p>Две</p></li></ol>"
        },
        // цитат
        {
            $"<blockquote><p>Цитат</p></blockquote>",
            $"<blockquote><p>Цитат</p></blockquote>"
        },
        // линия
        {
            $"<hr>",
            $"<hr />"
        },
        // снимка без надпис
        {
            $"<img src=\"{Snimka}\" alt=\"Писалка\">",
            $"<img src=\"{Snimka}\" alt=\"Писалка\" />"
        },
        // снимка с надпис
        {
            $"<figure class=\"snimka\"><img src=\"{Snimka}\" alt=\"Писалка\"><figcaption>Надпис под снимката</figcaption></figure>",
            $"<figure class=\"snimka\"><img src=\"{Snimka}\" alt=\"Писалка\" /><figcaption>Надпис под снимката</figcaption></figure>"
        },
        // галерия
        {
            $"<div class=\"galeriya\"><img src=\"{Snimka}\" alt=\"Едно\"><img src=\"{Snimka2}\" alt=\"\"><img src=\"{Snimka3}\" alt=\"Три\"></div>",
            $"<div class=\"galeriya\"><img src=\"{Snimka}\" alt=\"Едно\" /><img src=\"{Snimka2}\" alt=\"\" /><img src=\"{Snimka3}\" alt=\"Три\" /></div>"
        },
        // видео от YouTube с надпис
        {
            $"<figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"><figcaption>Видео с надпис</figcaption></figure>",
            $"<figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"><figcaption>Видео с надпис</figcaption></figure>"
        },
        // видео от Vimeo без надпис
        {
            $"<figure class=\"video\" data-video=\"vimeo:76979871\"></figure>",
            $"<figure class=\"video\" data-video=\"vimeo:76979871\"></figure>"
        },
        // бутон
        {
            $"<p class=\"buton\"><a href=\"/kategoriya/pisalki\">Виж писалките</a></p>",
            $"<p class=\"buton\"><a href=\"/kategoriya/pisalki\">Виж писалките</a></p>"
        },
        // бутон към чужд сайт
        {
            $"<p class=\"buton\"><a href=\"https://example.com/x\">Чужд сайт</a></p>",
            $"<p class=\"buton\"><a href=\"https://example.com/x\" rel=\"nofollow noopener\">Чужд сайт</a></p>"
        },
        // продукт
        {
            $"<div class=\"produkt-blok\" data-produkt=\"{Produkt}\"></div>",
            $"<div class=\"produkt-blok\" data-produkt=\"{Produkt}\"></div>"
        },
        // абзац, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><p>Абзац с <strong>удебелено</strong>, <em>курсив</em> и <a href=\"/kategoriya/pisalki\">връзка</a>.</p></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><p>Абзац с <strong>удебелено</strong>, <em>курсив</em> и <a href=\"/kategoriya/pisalki\">връзка</a>.</p></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // заглавие 2, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><h2>Заглавие две</h2></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><h2>Заглавие две</h2></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // заглавие 3, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><h3>Заглавие три</h3></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><h3>Заглавие три</h3></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // заглавие 4, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><h4>Заглавие четири</h4></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><h4>Заглавие четири</h4></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // заглавие 5, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><h5>Заглавие пет</h5></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><h5>Заглавие пет</h5></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // заглавие 6, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><h6>Заглавие шест</h6></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><h6>Заглавие шест</h6></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // списък, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><ul><li><p>Едно</p></li><li><p>Две</p></li></ul></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><ul><li><p>Едно</p></li><li><p>Две</p></li></ul></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // номериран списък, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><ol><li><p>Едно</p></li><li><p>Две</p></li></ol></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><ol><li><p>Едно</p></li><li><p>Две</p></li></ol></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // цитат, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><blockquote><p>Цитат</p></blockquote></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><blockquote><p>Цитат</p></blockquote></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // линия, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><hr></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><hr /></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // снимка без надпис, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><img src=\"{Snimka}\" alt=\"Писалка\"></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><img src=\"{Snimka}\" alt=\"Писалка\" /></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // снимка с надпис, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"snimka\"><img src=\"{Snimka}\" alt=\"Писалка\"><figcaption>Надпис под снимката</figcaption></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"snimka\"><img src=\"{Snimka}\" alt=\"Писалка\" /><figcaption>Надпис под снимката</figcaption></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // галерия, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><div class=\"galeriya\"><img src=\"{Snimka}\" alt=\"Едно\"><img src=\"{Snimka2}\" alt=\"\"><img src=\"{Snimka3}\" alt=\"Три\"></div></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><div class=\"galeriya\"><img src=\"{Snimka}\" alt=\"Едно\" /><img src=\"{Snimka2}\" alt=\"\" /><img src=\"{Snimka3}\" alt=\"Три\" /></div></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // видео от YouTube с надпис, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"><figcaption>Видео с надпис</figcaption></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"><figcaption>Видео с надпис</figcaption></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // видео от Vimeo без надпис, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"video\" data-video=\"vimeo:76979871\"></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"video\" data-video=\"vimeo:76979871\"></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // бутон, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><p class=\"buton\"><a href=\"/kategoriya/pisalki\">Виж писалките</a></p></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><p class=\"buton\"><a href=\"/kategoriya/pisalki\">Виж писалките</a></p></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // бутон към чужд сайт, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><p class=\"buton\"><a href=\"https://example.com/x\">Чужд сайт</a></p></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><p class=\"buton\"><a href=\"https://example.com/x\" rel=\"nofollow noopener\">Чужд сайт</a></p></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // продукт, в колона
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><div class=\"produkt-blok\" data-produkt=\"{Produkt}\"></div></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><div class=\"produkt-blok\" data-produkt=\"{Produkt}\"></div></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // „Прочети повече“
        {
            $"<p>Преди</p><!--more--><p>След</p>",
            $"<p>Преди</p><!--more--><p>След</p>"
        },
        // колони 50-50
        {
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><p>Ляво</p></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><p>Ляво</p></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // колони 33-66
        {
            $"<div class=\"koloni koloni--33-66\"><div class=\"kolona\"><p>Ляво</p></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--33-66\"><div class=\"kolona\"><p>Ляво</p></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // колони 66-33
        {
            $"<div class=\"koloni koloni--66-33\"><div class=\"kolona\"><p>Ляво</p></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            $"<div class=\"koloni koloni--66-33\"><div class=\"kolona\"><p>Ляво</p></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // колони 33-33-33
        {
            $"<div class=\"koloni koloni--33-33-33\"><div class=\"kolona\"><p>Едно</p></div><div class=\"kolona\"><p>Две</p></div><div class=\"kolona\"><p>Три</p></div></div>",
            $"<div class=\"koloni koloni--33-33-33\"><div class=\"kolona\"><p>Едно</p></div><div class=\"kolona\"><p>Две</p></div><div class=\"kolona\"><p>Три</p></div></div>"
        },
        // колони 25-50-25
        {
            $"<div class=\"koloni koloni--25-50-25\"><div class=\"kolona\"><p>Едно</p></div><div class=\"kolona\"><p>Две</p></div><div class=\"kolona\"><p>Три</p></div></div>",
            $"<div class=\"koloni koloni--25-50-25\"><div class=\"kolona\"><p>Едно</p></div><div class=\"kolona\"><p>Две</p></div><div class=\"kolona\"><p>Три</p></div></div>"
        },
        // h1 от „Код“ става h2
        {
            $"<h2>Заглавие едно</h2>",
            $"<h2>Заглавие едно</h2>"
        },
    };

    [Theory]
    [MemberData(nameof(IzhodatNaRedaktora))]
    public void Izhodat_na_redaktora_se_zapisva_po_dogovora(string otRedaktora, string vBazata) =>
        Assert.Equal(vBazata, HtmlSanitizer.CleanBlog(otRedaktora));

    [Theory]
    [MemberData(nameof(IzhodatNaRedaktora))]
    public void Zapisanoto_ot_redaktora_ne_se_promenya_pri_vtoro_chistene(string otRedaktora, string vBazata)
    {
        _ = otRedaktora;
        Assert.Equal(vBazata, HtmlSanitizer.CleanBlog(vBazata));
    }

    // --- Пада ---------------------------------------------------------------------

    [Theory]
    [InlineData("koloni evil")]
    [InlineData("koloni")]
    [InlineData("koloni koloni--40-60")]
    [InlineData("koloni koloni--50-50 evil")]
    [InlineData("koloni--50-50 koloni")]
    [InlineData("KOLONI koloni--50-50")]
    [InlineData("kolona evil")]
    [InlineData("evil")]
    [InlineData("")]
    public void Nepoznat_klas_na_div_pada_a_sadarzhanieto_ostava(string klas) =>
        Assert.Equal("<p>а</p>", HtmlSanitizer.CleanBlog($"<div class=\"{klas}\"><p>а</p></div>"));

    [Fact]
    public void Dalboko_vlozhen_div_v_kolona_ne_ya_zatvarya()
    {
        // Над тавана на влагането (20) отварящият пада; затварящият му не бива да
        // затвори колоната отвън.
        var vhod = "<div class=\"koloni koloni--50-50\"><div class=\"kolona\">"
            + string.Concat(Enumerable.Repeat("<div>", 25)) + "а"
            + string.Concat(Enumerable.Repeat("</div>", 25))
            + "<p>б</p></div><div class=\"kolona\"><p>в</p></div></div>";

        Assert.Equal(
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\">а<p>б</p></div><div class=\"kolona\"><p>в</p></div></div>",
            HtmlSanitizer.CleanBlog(vhod));
    }

    [Fact]
    public void Chuzhd_div_v_kolona_ne_ya_zatvarya() =>
        Assert.Equal(
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><p>а</p><p>б</p></div><div class=\"kolona\"><p>в</p></div></div>",
            HtmlSanitizer.CleanBlog(
                "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><div class=\"x\"><p>а</p></div><p>б</p></div>"
                + "<div class=\"kolona\"><p>в</p></div></div>"));

    [Fact]
    public void Chuzhda_figura_v_kolona_ne_ya_zatvarya() =>
        Assert.Equal(
            "<div class=\"kolona\"><p>а</p><p>б</p></div>",
            HtmlSanitizer.CleanBlog("<div class=\"kolona\"><figure><p>а</p></figure><p>б</p></div>"));

    [Fact]
    public void Onclick_i_vsyako_drugo_ne_se_prepisva() =>
        Assert.Equal(
            "<div class=\"kolona\"><p>а</p></div>",
            HtmlSanitizer.CleanBlog(
                "<div class=\"kolona\" onclick=\"alert(1)\" style=\"color: red\" id=\"x\" data-x=\"1\"><p onclick=\"alert(1)\">а</p></div>"));

    [Fact]
    public void Iframe_pada_zaedno_sas_sadarzhanieto() =>
        Assert.Equal(
            "<figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"></figure>",
            HtmlSanitizer.CleanBlog(
                "<figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\">"
                + "<iframe src=\"https://www.youtube.com/embed/dQw4w9WgXcQ\">x</iframe></figure>"));

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("JaVaScRiPt:alert(1)")]
    [InlineData("&#106;avascript:alert(1)")]
    [InlineData("java\tscript:alert(1)")]
    [InlineData("data:text/html,x")]
    public void Opasen_adres_v_buton_pada(string adres) =>
        Assert.Equal(
            "<p class=\"buton\"><a>Купи</a></p>",
            HtmlSanitizer.CleanBlog($"<p class=\"buton\"><a href=\"{adres}\">Купи</a></p>"));

    [Theory]
    [InlineData("youtube:dQw4w9WgXc")]
    [InlineData("youtube:dQw4w9WgXcQQ")]
    [InlineData("youtube:dQw4w9WgX\"c")]
    [InlineData("vimeo:12345")]
    [InlineData("vimeo:abc")]
    [InlineData("")]
    public void Losho_video_pada(string video) =>
        Assert.Equal(
            "<figcaption>а</figcaption>",
            HtmlSanitizer.CleanBlog($"<figure class=\"video\" data-video=\"{video}\"><figcaption>а</figcaption></figure>"));

    [Fact]
    public void Video_bez_data_video_pada() =>
        Assert.Equal(string.Empty, HtmlSanitizer.CleanBlog("<figure class=\"video\"></figure>"));

    [Theory]
    [InlineData("1 or 1=1")]
    [InlineData("")]
    [InlineData("0195f5a0-1c2d-7e3f-8a9b")]
    [InlineData("<script>")]
    public void Losh_produkt_pada(string id) =>
        Assert.Equal(
            string.Empty,
            HtmlSanitizer.CleanBlog($"<div class=\"produkt-blok\" data-produkt=\"{id}\"></div>"));

    [Fact]
    public void Idto_na_produkta_se_pishe_s_malki_bukvi_i_tireta() =>
        Assert.Equal(
            "<div class=\"produkt-blok\" data-produkt=\"0195f5a0-1c2d-7e3f-8a9b-0c1d2e3f4a5d\"></div>",
            HtmlSanitizer.CleanBlog(
                "<div class=\"produkt-blok\" data-produkt=\"0195F5A01C2D7E3F8A9B0C1D2E3F4A5D\"></div>"));

    [Fact]
    public void Data_video_varhu_div_pada() =>
        Assert.Equal(
            "<p>а</p>",
            HtmlSanitizer.CleanBlog("<div data-video=\"youtube:dQw4w9WgXcQ\"><p>а</p></div>"));

    [Fact]
    public void Data_produkt_varhu_figura_pada() =>
        Assert.Equal(
            "<p>а</p>",
            HtmlSanitizer.CleanBlog($"<figure data-produkt=\"{Produkt}\"><p>а</p></figure>"));

    [Fact]
    public void Klasat_se_dekodira_i_izravnyava() =>
        Assert.Equal(
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><p>а</p></div></div><p class=\"buton\"><a href=\"/x\">б</a></p>",
            HtmlSanitizer.CleanBlog(
                "<div class=\"  koloni&#32;&#10;  koloni--50-50 \"><div class=' kolona '><p>а</p></div></div>"
                + "<p class=\"&#98;uton\"><a href=\"/x\">б</a></p>"));

    [Fact]
    public void Nepoznat_klas_na_abzats_pada_a_abzatsat_ostava() =>
        Assert.Equal(
            "<p style=\"text-align: center;\">а</p>",
            HtmlSanitizer.CleanBlog("<p class=\"evil buton\" style=\"text-align: center;\">а</p>"));

    [Fact]
    public void Na_butona_stil_ne_se_pazi() =>
        Assert.Equal(
            "<p class=\"buton\"><a href=\"/x\">а</a></p>",
            HtmlSanitizer.CleanBlog("<p class=\"buton\" style=\"text-align: center;\"><a href=\"/x\">а</a></p>"));

    /// <summary>Заглавие 1 е заглавието на статията: в текста пада до текст.</summary>
    [Fact]
    public void Zaglavie_1_pada() =>
        Assert.Equal("а<p>б</p>", HtmlSanitizer.CleanBlog("<h1>а</h1><p>б</p>"));

    [Fact]
    public void Markerat_v_kolona_pada_a_gore_ostava() =>
        Assert.Equal(
            "<div class=\"kolona\"><p>а</p><p>б</p></div><!--more--><p>в</p>",
            HtmlSanitizer.CleanBlog("<div class=\"kolona\"><p>а</p><!--more--><p>б</p></div><!--more--><p>в</p>"));

    [Fact]
    public void Figcaption_e_bez_atributi() =>
        Assert.Equal(
            $"<figure class=\"snimka\"><img src=\"{Snimka}\" alt=\"а\" /><figcaption>б</figcaption></figure>",
            HtmlSanitizer.CleanBlog(
                $"<figure class=\"snimka\" style=\"x\"><img src=\"{Snimka}\" alt=\"а\" onerror=\"x\" />"
                + "<figcaption style=\"color: red\" class=\"z\">б</figcaption></figure>"));

    /// <summary>Самотна колона е безвредна: влагането не се проверява на сървъра.</summary>
    [Fact]
    public void Samotna_kolona_ostava() =>
        Assert.Equal(
            "<div class=\"kolona\"><p>а</p></div>",
            HtmlSanitizer.CleanBlog("<div class=\"kolona\"><p>а</p></div>"));

    [Fact]
    public void Nezatvorenite_blokove_se_zatvaryat() =>
        Assert.Equal(
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><p>а</p></div></div>",
            HtmlSanitizer.CleanBlog("<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><p>а"));

    // --- Продуктът и файлът остават каквито са -----------------------------------

    [Theory]
    [InlineData("<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><p>а</p></div></div>", "<p>а</p>")]
    [InlineData("<figure class=\"snimka\"><img src=\"/m/1\" alt=\"\" /><figcaption>б</figcaption></figure>", "<img src=\"/m/1\" alt=\"\" />б")]
    [InlineData("<figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"></figure>", "")]
    [InlineData("<p class=\"buton\"><a href=\"/x\">а</a></p>", "<p><a href=\"/x\">а</a></p>")]
    [InlineData("<div class=\"produkt-blok\" data-produkt=\"0195f5a0-1c2d-7e3f-8a9b-0c1d2e3f4a5d\"></div>", "")]
    [InlineData("<h1>а</h1>", "<h1>а</h1>")]
    public void Blogat_ne_vazhi_za_produkta(string vhod, string ochakvano) =>
        Assert.Equal(ochakvano, HtmlSanitizer.Clean(vhod));

    [Theory]
    [InlineData("<div class=\"kolona\"><p>а</p></div>", "<p>а</p>")]
    [InlineData("<p class=\"buton\"><a href=\"/x\">а</a></p>", "<p><a href=\"/x\">а</a></p>")]
    public void Blogat_ne_vazhi_za_fayla(string vhod, string ochakvano) =>
        Assert.Equal(ochakvano, HtmlSanitizer.CleanFileDescription(vhod));

    // --- Довършването (5.1, 5.3): снимка с размер и място, таблица, „Въпрос с отговор“ ---
    //
    // Новите редове в договора, всеки сам и в колона; второто чистене не променя
    // нищо. Изходите на редактора за новите блокове и статията с всеки блок, стар и
    // нов, са от пробата в браузъра (редактор → запис → редактор, същият документ).

    private const string Tablitsa =
        "<table class=\"tablitsa\"><tbody>"
        + "<tr><th><p>Перо</p></th><th><p>Ширина</p></th></tr>"
        + "<tr><td><p>EF</p></td><td><p>0,3 мм</p></td></tr>"
        + "<tr><td><p><strong>M</strong></p></td><td><p></p></td></tr>"
        + "</tbody></table>";

    private const string Vapros =
        "<details class=\"razgavane\"><summary>Колко трае патрончето?</summary>"
        + "<div class=\"razgavane__tyalo\"><p>Около <strong>две седмици</strong>, <a href=\"/blog\">виж още</a>.</p>"
        + "<ul><li><p>при всекидневно писане</p></li></ul><ol><li><p>едно</p></li></ol></div></details>";

    private static string VKolona(string blok) =>
        $"<div class=\"koloni koloni--50-50\"><div class=\"kolona\">{blok}</div><div class=\"kolona\"><p>Дясно</p></div></div>";

    public static TheoryData<string, string> NoviteRedove()
    {
        var redove = new TheoryData<string, string>();
        var sami = new List<(string Ot, string V)>
        {
            // Снимката: всяка позволена комбинация, с и без надпис.
            ($"<figure class=\"snimka snimka--50 snimka--sreda\"><img src=\"{Snimka}\" alt=\"Писалка\" /></figure>",
                $"<figure class=\"snimka snimka--50 snimka--sreda\"><img src=\"{Snimka}\" alt=\"Писалка\" /></figure>"),
            ($"<figure class=\"snimka snimka--75\"><img src=\"{Snimka}\" alt=\"а\" /><figcaption>Надпис</figcaption></figure>",
                $"<figure class=\"snimka snimka--75\"><img src=\"{Snimka}\" alt=\"а\" /><figcaption>Надпис</figcaption></figure>"),
            ($"<figure class=\"snimka snimka--33 snimka--dyasno\"><img src=\"{Snimka}\" alt=\"\" /></figure>",
                $"<figure class=\"snimka snimka--33 snimka--dyasno\"><img src=\"{Snimka}\" alt=\"\" /></figure>"),
            ($"<figure class=\"snimka snimka--sreda\"><img src=\"{Snimka}\" alt=\"\" /></figure>",
                $"<figure class=\"snimka snimka--sreda\"><img src=\"{Snimka}\" alt=\"\" /></figure>"),
            ($"<figure class=\"snimka snimka--dyasno\"><img src=\"{Snimka}\" alt=\"\" /><figcaption>б</figcaption></figure>",
                $"<figure class=\"snimka snimka--dyasno\"><img src=\"{Snimka}\" alt=\"\" /><figcaption>б</figcaption></figure>"),
            (Tablitsa, Tablitsa),
            (Vapros, Vapros),
        };

        foreach (var (ot, v) in sami)
        {
            redove.Add(ot, v);
            redove.Add(VKolona(ot), VKolona(v));
        }

        return redove;
    }

    [Theory]
    [MemberData(nameof(NoviteRedove))]
    public void Noviyat_blok_ostava(string otRedaktora, string vBazata) =>
        Assert.Equal(vBazata, HtmlSanitizer.CleanBlog(otRedaktora));

    [Theory]
    [MemberData(nameof(NoviteRedove))]
    public void Vtoroto_chistene_ne_promenya_nishto(string otRedaktora, string vBazata) =>
        Assert.Equal(vBazata, HtmlSanitizer.CleanBlog(HtmlSanitizer.CleanBlog(otRedaktora)));

    /// <summary>
    /// Изходът на редактора на статията за новите блокове, какъвто го праща
    /// страницата (5.3): записан от пробата в браузъра (всеки нов блок сам и в
    /// колона), дясната страна е отговорът на сървъра. Разликите с лявата са само
    /// тези от продукта: празните елементи с `/>`.
    /// </summary>
    public static TheoryData<string, string> IzhodatNaRedaktoraNoviBlokove => new()
    {
        // snimka50Sreda
        {
            "<figure class=\"snimka snimka--50 snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\"></figure>",
            "<figure class=\"snimka snimka--50 snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\" /></figure>"
        },
        // snimka75Nadpis
        {
            "<figure class=\"snimka snimka--75\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"Мастило\"><figcaption>Три четвърти</figcaption></figure>",
            "<figure class=\"snimka snimka--75\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"Мастило\" /><figcaption>Три четвърти</figcaption></figure>"
        },
        // snimka33Dyasno
        {
            "<figure class=\"snimka snimka--33 snimka--dyasno\"><img src=\"/media/01a2d628-f9e2-7ec9-9122-0a8493d6488b/gallery\" alt=\"\"></figure>",
            "<figure class=\"snimka snimka--33 snimka--dyasno\"><img src=\"/media/01a2d628-f9e2-7ec9-9122-0a8493d6488b/gallery\" alt=\"\" /></figure>"
        },
        // snimkaSreda
        {
            "<figure class=\"snimka snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Цяла в средата\"></figure>",
            "<figure class=\"snimka snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Цяла в средата\" /></figure>"
        },
        // snimkaDyasnoNadpis
        {
            "<figure class=\"snimka snimka--dyasno\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"\"><figcaption>Вдясно</figcaption></figure>",
            "<figure class=\"snimka snimka--dyasno\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"\" /><figcaption>Вдясно</figcaption></figure>"
        },
        // tablitsa
        {
            "<table class=\"tablitsa\"><tbody><tr><th><p>Перо</p></th><th><p>Ширина</p></th><th><p>За кого</p></th></tr><tr><td><p>EF</p></td><td><p>0,3 мм</p></td><td><p>Дребен <strong>почерк</strong></p></td></tr><tr><td><p>M</p></td><td><p></p></td><td><p>Всеки ден</p><p>И втори абзац</p></td></tr></tbody></table>",
            "<table class=\"tablitsa\"><tbody><tr><th><p>Перо</p></th><th><p>Ширина</p></th><th><p>За кого</p></th></tr><tr><td><p>EF</p></td><td><p>0,3 мм</p></td><td><p>Дребен <strong>почерк</strong></p></td></tr><tr><td><p>M</p></td><td><p></p></td><td><p>Всеки ден</p><p>И втори абзац</p></td></tr></tbody></table>"
        },
        // tablitsaBezZaglaven
        {
            "<table class=\"tablitsa\"><tbody><tr><td><p>а</p></td><td><p>б</p></td></tr><tr><td><p>в</p></td><td><p>г</p></td></tr></tbody></table>",
            "<table class=\"tablitsa\"><tbody><tr><td><p>а</p></td><td><p>б</p></td></tr><tr><td><p>в</p></td><td><p>г</p></td></tr></tbody></table>"
        },
        // vapros
        {
            "<details class=\"razgavane\"><summary>Колко трае патрончето?</summary><div class=\"razgavane__tyalo\"><p>Около <strong>две седмици</strong> при <a href=\"/blog\">всекидневно</a> писане.</p><ul><li><p>зависи от перото</p></li></ul><ol><li><p>първо</p></li><li><p>второ</p></li></ol></div></details>",
            "<details class=\"razgavane\"><summary>Колко трае патрончето?</summary><div class=\"razgavane__tyalo\"><p>Около <strong>две седмици</strong> при <a href=\"/blog\">всекидневно</a> писане.</p><ul><li><p>зависи от перото</p></li></ul><ol><li><p>първо</p></li><li><p>второ</p></li></ol></div></details>"
        },
        // vaprosPrazen
        {
            "<details class=\"razgavane\"><summary></summary><div class=\"razgavane__tyalo\"><p></p></div></details>",
            "<details class=\"razgavane\"><summary></summary><div class=\"razgavane__tyalo\"><p></p></div></details>"
        },
        // snimka50Sreda в колона
        {
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"snimka snimka--50 snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\"></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"snimka snimka--50 snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\" /></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // snimka75Nadpis в колона
        {
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"snimka snimka--75\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"Мастило\"><figcaption>Три четвърти</figcaption></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"snimka snimka--75\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"Мастило\" /><figcaption>Три четвърти</figcaption></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // snimka33Dyasno в колона
        {
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"snimka snimka--33 snimka--dyasno\"><img src=\"/media/01a2d628-f9e2-7ec9-9122-0a8493d6488b/gallery\" alt=\"\"></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"snimka snimka--33 snimka--dyasno\"><img src=\"/media/01a2d628-f9e2-7ec9-9122-0a8493d6488b/gallery\" alt=\"\" /></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // snimkaSreda в колона
        {
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"snimka snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Цяла в средата\"></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"snimka snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Цяла в средата\" /></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // snimkaDyasnoNadpis в колона
        {
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"snimka snimka--dyasno\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"\"><figcaption>Вдясно</figcaption></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><figure class=\"snimka snimka--dyasno\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"\" /><figcaption>Вдясно</figcaption></figure></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // tablitsa в колона
        {
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><table class=\"tablitsa\"><tbody><tr><th><p>Перо</p></th><th><p>Ширина</p></th><th><p>За кого</p></th></tr><tr><td><p>EF</p></td><td><p>0,3 мм</p></td><td><p>Дребен <strong>почерк</strong></p></td></tr><tr><td><p>M</p></td><td><p></p></td><td><p>Всеки ден</p><p>И втори абзац</p></td></tr></tbody></table></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><table class=\"tablitsa\"><tbody><tr><th><p>Перо</p></th><th><p>Ширина</p></th><th><p>За кого</p></th></tr><tr><td><p>EF</p></td><td><p>0,3 мм</p></td><td><p>Дребен <strong>почерк</strong></p></td></tr><tr><td><p>M</p></td><td><p></p></td><td><p>Всеки ден</p><p>И втори абзац</p></td></tr></tbody></table></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // tablitsaBezZaglaven в колона
        {
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><table class=\"tablitsa\"><tbody><tr><td><p>а</p></td><td><p>б</p></td></tr><tr><td><p>в</p></td><td><p>г</p></td></tr></tbody></table></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><table class=\"tablitsa\"><tbody><tr><td><p>а</p></td><td><p>б</p></td></tr><tr><td><p>в</p></td><td><p>г</p></td></tr></tbody></table></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // vapros в колона
        {
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><details class=\"razgavane\"><summary>Колко трае патрончето?</summary><div class=\"razgavane__tyalo\"><p>Около <strong>две седмици</strong> при <a href=\"/blog\">всекидневно</a> писане.</p><ul><li><p>зависи от перото</p></li></ul><ol><li><p>първо</p></li><li><p>второ</p></li></ol></div></details></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><details class=\"razgavane\"><summary>Колко трае патрончето?</summary><div class=\"razgavane__tyalo\"><p>Около <strong>две седмици</strong> при <a href=\"/blog\">всекидневно</a> писане.</p><ul><li><p>зависи от перото</p></li></ul><ol><li><p>първо</p></li><li><p>второ</p></li></ol></div></details></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // vaprosPrazen в колона
        {
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><details class=\"razgavane\"><summary></summary><div class=\"razgavane__tyalo\"><p></p></div></details></div><div class=\"kolona\"><p>Дясно</p></div></div>",
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\"><details class=\"razgavane\"><summary></summary><div class=\"razgavane__tyalo\"><p></p></div></details></div><div class=\"kolona\"><p>Дясно</p></div></div>"
        },
        // всичко наведнъж: всеки блок, стар и нов, извън и в колона
        {
            "<p>Абзац с <strong>удебелено</strong>, <em>курсив</em> и <a href=\"/kategoriya/pisalki\">връзка</a>.</p><h2>Заглавие две</h2><h3>Заглавие три</h3><h4>Заглавие четири</h4><h5>Заглавие пет</h5><h6>Заглавие шест</h6><ul><li><p>Едно</p></li><li><p>Две</p></li></ul><ol><li><p>Едно</p></li><li><p>Две</p></li></ol><blockquote><p>Цитат</p></blockquote><hr><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\"><figure class=\"snimka\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\"><figcaption>Надпис под снимката</figcaption></figure><div class=\"galeriya\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Едно\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"\"><img src=\"/media/01a2d628-f9e2-7ec9-9122-0a8493d6488b/gallery\" alt=\"Три\"></div><figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"><figcaption>Видео с надпис</figcaption></figure><figure class=\"video\" data-video=\"vimeo:76979871\"></figure><p class=\"buton\"><a href=\"/kategoriya/pisalki\">Виж писалките</a></p><p class=\"buton\"><a href=\"https://example.com/x\">Чужд сайт</a></p><div class=\"produkt-blok\" data-produkt=\"01a2d627-b089-7b03-bc02-3cceefbccaed\"></div><figure class=\"snimka snimka--50 snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\"></figure><figure class=\"snimka snimka--75\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"Мастило\"><figcaption>Три четвърти</figcaption></figure><figure class=\"snimka snimka--33 snimka--dyasno\"><img src=\"/media/01a2d628-f9e2-7ec9-9122-0a8493d6488b/gallery\" alt=\"\"></figure><figure class=\"snimka snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Цяла в средата\"></figure><figure class=\"snimka snimka--dyasno\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"\"><figcaption>Вдясно</figcaption></figure><table class=\"tablitsa\"><tbody><tr><th><p>Перо</p></th><th><p>Ширина</p></th><th><p>За кого</p></th></tr><tr><td><p>EF</p></td><td><p>0,3 мм</p></td><td><p>Дребен <strong>почерк</strong></p></td></tr><tr><td><p>M</p></td><td><p></p></td><td><p>Всеки ден</p><p>И втори абзац</p></td></tr></tbody></table><table class=\"tablitsa\"><tbody><tr><td><p>а</p></td><td><p>б</p></td></tr><tr><td><p>в</p></td><td><p>г</p></td></tr></tbody></table><details class=\"razgavane\"><summary>Колко трае патрончето?</summary><div class=\"razgavane__tyalo\"><p>Около <strong>две седмици</strong> при <a href=\"/blog\">всекидневно</a> писане.</p><ul><li><p>зависи от перото</p></li></ul><ol><li><p>първо</p></li><li><p>второ</p></li></ol></div></details><details class=\"razgavane\"><summary></summary><div class=\"razgavane__tyalo\"><p></p></div></details><p>Преди</p><!--more--><p>След</p><div class=\"koloni koloni--33-33-33\"><div class=\"kolona\"><p>Абзац с <strong>удебелено</strong>, <em>курсив</em> и <a href=\"/kategoriya/pisalki\">връзка</a>.</p><h2>Заглавие две</h2><h3>Заглавие три</h3><h4>Заглавие четири</h4><h5>Заглавие пет</h5><h6>Заглавие шест</h6><ul><li><p>Едно</p></li><li><p>Две</p></li></ul><ol><li><p>Едно</p></li><li><p>Две</p></li></ol><blockquote><p>Цитат</p></blockquote><hr><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\"><figure class=\"snimka\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\"><figcaption>Надпис под снимката</figcaption></figure><div class=\"galeriya\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Едно\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"\"><img src=\"/media/01a2d628-f9e2-7ec9-9122-0a8493d6488b/gallery\" alt=\"Три\"></div><figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"><figcaption>Видео с надпис</figcaption></figure><figure class=\"video\" data-video=\"vimeo:76979871\"></figure><p class=\"buton\"><a href=\"/kategoriya/pisalki\">Виж писалките</a></p><p class=\"buton\"><a href=\"https://example.com/x\">Чужд сайт</a></p><div class=\"produkt-blok\" data-produkt=\"01a2d627-b089-7b03-bc02-3cceefbccaed\"></div></div><div class=\"kolona\"><figure class=\"snimka snimka--50 snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\"></figure><figure class=\"snimka snimka--75\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"Мастило\"><figcaption>Три четвърти</figcaption></figure><figure class=\"snimka snimka--33 snimka--dyasno\"><img src=\"/media/01a2d628-f9e2-7ec9-9122-0a8493d6488b/gallery\" alt=\"\"></figure><figure class=\"snimka snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Цяла в средата\"></figure><figure class=\"snimka snimka--dyasno\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"\"><figcaption>Вдясно</figcaption></figure><table class=\"tablitsa\"><tbody><tr><th><p>Перо</p></th><th><p>Ширина</p></th><th><p>За кого</p></th></tr><tr><td><p>EF</p></td><td><p>0,3 мм</p></td><td><p>Дребен <strong>почерк</strong></p></td></tr><tr><td><p>M</p></td><td><p></p></td><td><p>Всеки ден</p><p>И втори абзац</p></td></tr></tbody></table><table class=\"tablitsa\"><tbody><tr><td><p>а</p></td><td><p>б</p></td></tr><tr><td><p>в</p></td><td><p>г</p></td></tr></tbody></table><details class=\"razgavane\"><summary>Колко трае патрончето?</summary><div class=\"razgavane__tyalo\"><p>Около <strong>две седмици</strong> при <a href=\"/blog\">всекидневно</a> писане.</p><ul><li><p>зависи от перото</p></li></ul><ol><li><p>първо</p></li><li><p>второ</p></li></ol></div></details><details class=\"razgavane\"><summary></summary><div class=\"razgavane__tyalo\"><p></p></div></details></div><div class=\"kolona\"><p>Три</p></div></div>",
            "<p>Абзац с <strong>удебелено</strong>, <em>курсив</em> и <a href=\"/kategoriya/pisalki\">връзка</a>.</p><h2>Заглавие две</h2><h3>Заглавие три</h3><h4>Заглавие четири</h4><h5>Заглавие пет</h5><h6>Заглавие шест</h6><ul><li><p>Едно</p></li><li><p>Две</p></li></ul><ol><li><p>Едно</p></li><li><p>Две</p></li></ol><blockquote><p>Цитат</p></blockquote><hr /><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\" /><figure class=\"snimka\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\" /><figcaption>Надпис под снимката</figcaption></figure><div class=\"galeriya\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Едно\" /><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"\" /><img src=\"/media/01a2d628-f9e2-7ec9-9122-0a8493d6488b/gallery\" alt=\"Три\" /></div><figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"><figcaption>Видео с надпис</figcaption></figure><figure class=\"video\" data-video=\"vimeo:76979871\"></figure><p class=\"buton\"><a href=\"/kategoriya/pisalki\">Виж писалките</a></p><p class=\"buton\"><a href=\"https://example.com/x\" rel=\"nofollow noopener\">Чужд сайт</a></p><div class=\"produkt-blok\" data-produkt=\"01a2d627-b089-7b03-bc02-3cceefbccaed\"></div><figure class=\"snimka snimka--50 snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\" /></figure><figure class=\"snimka snimka--75\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"Мастило\" /><figcaption>Три четвърти</figcaption></figure><figure class=\"snimka snimka--33 snimka--dyasno\"><img src=\"/media/01a2d628-f9e2-7ec9-9122-0a8493d6488b/gallery\" alt=\"\" /></figure><figure class=\"snimka snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Цяла в средата\" /></figure><figure class=\"snimka snimka--dyasno\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"\" /><figcaption>Вдясно</figcaption></figure><table class=\"tablitsa\"><tbody><tr><th><p>Перо</p></th><th><p>Ширина</p></th><th><p>За кого</p></th></tr><tr><td><p>EF</p></td><td><p>0,3 мм</p></td><td><p>Дребен <strong>почерк</strong></p></td></tr><tr><td><p>M</p></td><td><p></p></td><td><p>Всеки ден</p><p>И втори абзац</p></td></tr></tbody></table><table class=\"tablitsa\"><tbody><tr><td><p>а</p></td><td><p>б</p></td></tr><tr><td><p>в</p></td><td><p>г</p></td></tr></tbody></table><details class=\"razgavane\"><summary>Колко трае патрончето?</summary><div class=\"razgavane__tyalo\"><p>Около <strong>две седмици</strong> при <a href=\"/blog\">всекидневно</a> писане.</p><ul><li><p>зависи от перото</p></li></ul><ol><li><p>първо</p></li><li><p>второ</p></li></ol></div></details><details class=\"razgavane\"><summary></summary><div class=\"razgavane__tyalo\"><p></p></div></details><p>Преди</p><!--more--><p>След</p><div class=\"koloni koloni--33-33-33\"><div class=\"kolona\"><p>Абзац с <strong>удебелено</strong>, <em>курсив</em> и <a href=\"/kategoriya/pisalki\">връзка</a>.</p><h2>Заглавие две</h2><h3>Заглавие три</h3><h4>Заглавие четири</h4><h5>Заглавие пет</h5><h6>Заглавие шест</h6><ul><li><p>Едно</p></li><li><p>Две</p></li></ul><ol><li><p>Едно</p></li><li><p>Две</p></li></ol><blockquote><p>Цитат</p></blockquote><hr /><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\" /><figure class=\"snimka\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\" /><figcaption>Надпис под снимката</figcaption></figure><div class=\"galeriya\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Едно\" /><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"\" /><img src=\"/media/01a2d628-f9e2-7ec9-9122-0a8493d6488b/gallery\" alt=\"Три\" /></div><figure class=\"video\" data-video=\"youtube:dQw4w9WgXcQ\"><figcaption>Видео с надпис</figcaption></figure><figure class=\"video\" data-video=\"vimeo:76979871\"></figure><p class=\"buton\"><a href=\"/kategoriya/pisalki\">Виж писалките</a></p><p class=\"buton\"><a href=\"https://example.com/x\" rel=\"nofollow noopener\">Чужд сайт</a></p><div class=\"produkt-blok\" data-produkt=\"01a2d627-b089-7b03-bc02-3cceefbccaed\"></div></div><div class=\"kolona\"><figure class=\"snimka snimka--50 snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Писалка\" /></figure><figure class=\"snimka snimka--75\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"Мастило\" /><figcaption>Три четвърти</figcaption></figure><figure class=\"snimka snimka--33 snimka--dyasno\"><img src=\"/media/01a2d628-f9e2-7ec9-9122-0a8493d6488b/gallery\" alt=\"\" /></figure><figure class=\"snimka snimka--sreda\"><img src=\"/media/01a2d628-fad6-75b0-a31e-ac56443a8d1c/gallery\" alt=\"Цяла в средата\" /></figure><figure class=\"snimka snimka--dyasno\"><img src=\"/media/01a2d628-fa65-7340-8304-1fbfe1ccfbfa/gallery\" alt=\"\" /><figcaption>Вдясно</figcaption></figure><table class=\"tablitsa\"><tbody><tr><th><p>Перо</p></th><th><p>Ширина</p></th><th><p>За кого</p></th></tr><tr><td><p>EF</p></td><td><p>0,3 мм</p></td><td><p>Дребен <strong>почерк</strong></p></td></tr><tr><td><p>M</p></td><td><p></p></td><td><p>Всеки ден</p><p>И втори абзац</p></td></tr></tbody></table><table class=\"tablitsa\"><tbody><tr><td><p>а</p></td><td><p>б</p></td></tr><tr><td><p>в</p></td><td><p>г</p></td></tr></tbody></table><details class=\"razgavane\"><summary>Колко трае патрончето?</summary><div class=\"razgavane__tyalo\"><p>Около <strong>две седмици</strong> при <a href=\"/blog\">всекидневно</a> писане.</p><ul><li><p>зависи от перото</p></li></ul><ol><li><p>първо</p></li><li><p>второ</p></li></ol></div></details><details class=\"razgavane\"><summary></summary><div class=\"razgavane__tyalo\"><p></p></div></details></div><div class=\"kolona\"><p>Три</p></div></div>"
        },
    };

    [Theory]
    [MemberData(nameof(IzhodatNaRedaktoraNoviBlokove))]
    public void Izhodat_na_redaktora_za_novite_blokove_se_zapisva_po_dogovora(string otRedaktora, string vBazata) =>
        Assert.Equal(vBazata, HtmlSanitizer.CleanBlog(otRedaktora));

    [Theory]
    [MemberData(nameof(IzhodatNaRedaktoraNoviBlokove))]
    public void Zapisanoto_za_novite_blokove_ne_se_promenya_pri_vtoro_chistene(string otRedaktora, string vBazata)
    {
        _ = otRedaktora;
        Assert.Equal(vBazata, HtmlSanitizer.CleanBlog(vBazata));
    }

    // --- Снимката: друга комбинация пада, снимката остава ---------------------------

    [Theory]
    [InlineData("snimka snimka--sreda snimka--50")]
    [InlineData("snimka snimka--40")]
    [InlineData("snimka snimka--50 snimka--75")]
    [InlineData("snimka snimka--sreda snimka--dyasno")]
    [InlineData("snimka snimka--50 evil")]
    [InlineData("snimka--50 snimka")]
    [InlineData("SNIMKA snimka--50")]
    public void Drugi_klasove_na_snimkata_padat_a_snimkata_ostava(string klas) =>
        Assert.Equal(
            $"<img src=\"{Snimka}\" alt=\"а\" />",
            HtmlSanitizer.CleanBlog($"<figure class=\"{klas}\"><img src=\"{Snimka}\" alt=\"а\" /></figure>"));

    [Fact]
    public void Klasat_na_snimkata_se_izravnyava() =>
        Assert.Equal(
            $"<figure class=\"snimka snimka--50 snimka--sreda\"><img src=\"{Snimka}\" alt=\"а\" /></figure>",
            HtmlSanitizer.CleanBlog($"<figure class=\"  snimka   snimka--50&#32;snimka--sreda \" style=\"width: 10px\"><img src=\"{Snimka}\" alt=\"а\" width=\"20\" /></figure>"));

    // --- Таблицата -------------------------------------------------------------------

    [Fact]
    public void Klasat_na_tablitsata_se_pishe_nanovo_a_drugoto_pada() =>
        Assert.Equal(
            "<table class=\"tablitsa\"><tbody><tr><th><p>а</p></th><td><p>б</p></td></tr></tbody></table>",
            HtmlSanitizer.CleanBlog(
                "<table class=\"evil\" style=\"width: 900px\" border=\"1\" onclick=\"alert(1)\"><tbody class=\"x\">"
                + "<tr style=\"color: red\"><th colspan=\"2\" rowspan=\"3\" width=\"100\"><p>а</p></th>"
                + "<td style=\"background: red\" onclick=\"x\"><p>б</p></td></tr></tbody></table>"));

    [Fact]
    public void Tablitsa_bez_klas_poluchava_klasa() =>
        Assert.Equal(
            "<table class=\"tablitsa\"><tbody><tr><td><p>а</p></td></tr></tbody></table>",
            HtmlSanitizer.CleanBlog("<table><tbody><tr><td><p>а</p></td></tr></tbody></table>"));

    // --- „Въпрос с отговор“ -----------------------------------------------------------

    [Fact]
    public void Klasat_na_razgavaneto_se_pishe_nanovo_a_open_pada() =>
        Assert.Equal(
            "<details class=\"razgavane\"><summary>В</summary><div class=\"razgavane__tyalo\"><p>О</p></div></details>",
            HtmlSanitizer.CleanBlog(
                "<details open class=\"x\" style=\"color: red\" ontoggle=\"alert(1)\"><summary class=\"y\" onclick=\"x\">В</summary>"
                + "<div class=\"razgavane__tyalo\" style=\"x\"><p>О</p></div></details>"));

    [Fact]
    public void V_summary_formatirane_nyama_tekstat_ostava() =>
        Assert.Equal(
            "<details class=\"razgavane\"><summary>Колко трае патрончето и кое?</summary><div class=\"razgavane__tyalo\"><p>О</p></div></details>",
            HtmlSanitizer.CleanBlog(
                "<details class=\"razgavane\"><summary><strong>Колко</strong> трае <a href=\"/x\">патрончето</a> и <span style=\"color: #6b2f38;\">кое</span>?"
                + $"<img src=\"{Snimka}\" alt=\"\" /><br></summary><div class=\"razgavane__tyalo\"><p>О</p></div></details>"));

    [Fact]
    public void Div_v_summary_ne_zatvarya_kolonata() =>
        Assert.Equal(
            "<div class=\"kolona\"><details class=\"razgavane\"><summary>ВЪ</summary><div class=\"razgavane__tyalo\"><p>О</p></div></details><p>след</p></div>",
            HtmlSanitizer.CleanBlog(
                "<div class=\"kolona\"><details class=\"razgavane\"><summary>В<div class=\"kolona\">Ъ</div></summary>"
                + "<div class=\"razgavane__tyalo\"><p>О</p></div></details><p>след</p></div>"));

    [Theory]
    [InlineData("razgavane__tyalo evil")]
    [InlineData("razgavane")]
    public void Nepoznat_klas_na_tyaloto_pada(string klas) =>
        Assert.Equal("<p>О</p>", HtmlSanitizer.CleanBlog($"<div class=\"{klas}\"><p>О</p></div>"));

    // --- Таванът на влагането ------------------------------------------------------------

    /// <summary>
    /// Отварящ етикет над тавана (20) пада; ако не се помни като паднал, затварящият
    /// му затваря външния етикет със същото име — клетка би затворила клетката
    /// отвън, а след нея и колоната.
    /// </summary>
    [Theory]
    [InlineData("<table><tbody><tr><td>", "</td></tr></tbody></table>", "td", "<table class=\"tablitsa\"><tbody><tr><td>", "</td></tr></tbody></table>")]
    [InlineData("<table><tbody><tr><th>", "</th></tr></tbody></table>", "th", "<table class=\"tablitsa\"><tbody><tr><th>", "</th></tr></tbody></table>")]
    [InlineData("<table><tbody><tr>", "</tr></tbody></table>", "tr", "<table class=\"tablitsa\"><tbody><tr>", "</tr></tbody></table>")]
    [InlineData("<table><tbody>", "</tbody></table>", "tbody", "<table class=\"tablitsa\"><tbody>", "</tbody></table>")]
    [InlineData("<table>", "</table>", "table", "<table class=\"tablitsa\">", "</table>")]
    [InlineData("<details>", "</details>", "details", "<details class=\"razgavane\">", "</details>")]
    public void Padnal_nad_tavana_ne_zatvarya_vanshniya(string otvori, string zatvori, string etiket, string otvoriIzhod, string zatvoriIzhod)
    {
        var otvoreni = 2 + otvori.Count(znak => znak == '<');
        var divove = 20 - otvoreni;
        var vhod = "<div class=\"koloni koloni--50-50\"><div class=\"kolona\">" + otvori
            + string.Concat(Enumerable.Repeat("<div>", divove))
            + $"<{etiket}>а</{etiket}>"
            + string.Concat(Enumerable.Repeat("</div>", divove))
            + "<p>б</p>" + zatvori + "</div><div class=\"kolona\"><p>в</p></div></div>";

        Assert.Equal(
            "<div class=\"koloni koloni--50-50\"><div class=\"kolona\">" + otvoriIzhod + "а<p>б</p>" + zatvoriIzhod
            + "</div><div class=\"kolona\"><p>в</p></div></div>",
            HtmlSanitizer.CleanBlog(vhod));
    }

    // --- Продуктът и файлът не се променят ------------------------------------------------

    [Theory]
    [InlineData(Tablitsa, "<p>Перо</p><p>Ширина</p><p>EF</p><p>0,3 мм</p><p><strong>M</strong></p><p></p>")]
    [InlineData("<details class=\"razgavane\"><summary>В</summary><div class=\"razgavane__tyalo\"><p>О</p></div></details>", "В<p>О</p>")]
    [InlineData("<figure class=\"snimka snimka--50\"><img src=\"/m/1\" alt=\"\" /></figure>", "<img src=\"/m/1\" alt=\"\" />")]
    public void Za_produkta_novite_padat_kakto_dosega(string vhod, string ochakvano) =>
        Assert.Equal(ochakvano, HtmlSanitizer.Clean(vhod));

    [Theory]
    [InlineData(Tablitsa, "<p>Перо</p><p>Ширина</p><p>EF</p><p>0,3 мм</p><p><strong>M</strong></p><p></p>")]
    [InlineData("<details><summary>В</summary><p>О</p></details>", "В<p>О</p>")]
    public void Za_fayla_novite_padat_kakto_dosega(string vhod, string ochakvano) =>
        Assert.Equal(ochakvano, HtmlSanitizer.CleanFileDescription(vhod));

    // --- В магазина (5.3) -----------------------------------------------------------------

    [Fact]
    public void V_magazina_tablitsata_e_v_obvivka_a_v_bazata_nyama()
    {
        var zapis = HtmlSanitizer.CleanBlog(Tablitsa + "<p>след</p>" + VKolona(Tablitsa));

        Assert.DoesNotContain("tablitsa-obvivka", zapis, StringComparison.Ordinal);

        var magazin = BlogContent.ZaMagazina(zapis, new Dictionary<Guid, BlogProductCard>()).Html;
        const string Obvivka = "<div class=\"tablitsa-obvivka\" role=\"region\" aria-label=\"Таблица\" tabindex=\"0\">";

        Assert.Equal(
            Obvivka + Tablitsa + "</div><p>след</p>" + VKolona(Obvivka + Tablitsa + "</div>"),
            magazin);
    }

    [Fact]
    public void Minutite_i_otkasat_broyat_kletkite_bez_da_slepvat_dumite()
    {
        var zapis = HtmlSanitizer.CleanBlog(Tablitsa + Vapros);

        Assert.Equal(
            "Перо Ширина EF 0,3 мм M Колко трае патрончето? Около две седмици, виж още. при всекидневно писане едно",
            BlogExcerpt.Ot(zapis));
        Assert.Equal(18, BlogReading.Dumi(zapis));
    }
}
