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
}
