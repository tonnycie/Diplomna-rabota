using Pero.Domain.Common;

namespace Pero.UnitTests.Common;

/// <summary>
/// Договорът между редактора на описанията и сървъра (Р196): каквото редакторът
/// може да произведе, `Clean` го пази. Всеки ред е едно действие от лентата.
/// Лявата страна се проверява в браузъра, дясната е тук.
/// </summary>
public class HtmlSanitizerDogovorTests
{
    /// <summary>Какво праща редакторът → какво остава в базата.</summary>
    public static TheoryData<string, string> Dogovorat => new()
    {
        { "<p>Едно <strong>две</strong> три</p>", "<p>Едно <strong>две</strong> три</p>" },
        { "<p>Едно <em>две</em> три</p>", "<p>Едно <em>две</em> три</p>" },
        { "<p>Едно <del>две</del> три</p>", "<p>Едно <del>две</del> три</p>" },
        {
            "<p>Едно <span style=\"color: #6b2f38;\">две</span> три</p>",
            "<p>Едно <span style=\"color: #6b2f38;\">две</span> три</p>"
        },
        {
            "<p>Едно <a href=\"https://pero.bg/x\">две</a> три</p>",
            "<p>Едно <a href=\"https://pero.bg/x\" rel=\"nofollow noopener\">две</a> три</p>"
        },
        {
            "<p>Едно <a href=\"/marka/pero\">две</a> три</p>",
            "<p>Едно <a href=\"/marka/pero\">две</a> три</p>"
        },
        { "<h1>Едно две три</h1>", "<h1>Едно две три</h1>" },
        { "<h2>Едно две три</h2>", "<h2>Едно две три</h2>" },
        { "<h3>Едно две три</h3>", "<h3>Едно две три</h3>" },
        { "<h4>Едно две три</h4>", "<h4>Едно две три</h4>" },
        { "<h5>Едно две три</h5>", "<h5>Едно две три</h5>" },
        { "<h6>Едно две три</h6>", "<h6>Едно две три</h6>" },
        { "<p style=\"text-align: left;\">Едно</p>", "<p style=\"text-align: left;\">Едно</p>" },
        { "<p style=\"text-align: center;\">Едно</p>", "<p style=\"text-align: center;\">Едно</p>" },
        { "<p style=\"text-align: right;\">Едно</p>", "<p style=\"text-align: right;\">Едно</p>" },
        { "<p style=\"padding-left: 40px;\">Едно</p>", "<p style=\"padding-left: 40px;\">Едно</p>" },
        { "<p style=\"padding-left: 80px;\">Едно</p>", "<p style=\"padding-left: 80px;\">Едно</p>" },
        { "<p style=\"padding-left: 120px;\">Едно</p>", "<p style=\"padding-left: 120px;\">Едно</p>" },
        { "<p style=\"padding-left: 160px;\">Едно</p>", "<p style=\"padding-left: 160px;\">Едно</p>" },
        {
            "<h2 style=\"text-align: center; padding-left: 80px;\">Едно</h2>",
            "<h2 style=\"text-align: center; padding-left: 80px;\">Едно</h2>"
        },
        {
            "<ul><li><p>Едно</p><ul><li><p>Две</p></li></ul></li></ul>",
            "<ul><li><p>Едно</p><ul><li><p>Две</p></li></ul></li></ul>"
        },
        {
            "<ol><li><p>Едно</p><ol><li><p>Две</p></li></ol></li></ol>",
            "<ol><li><p>Едно</p><ol><li><p>Две</p></li></ol></li></ol>"
        },
        { "<blockquote><p>Едно</p></blockquote>", "<blockquote><p>Едно</p></blockquote>" },
        { "<p>Едно</p><hr>", "<p>Едно</p><hr />" },
        { "<p>Едно<br>две</p>", "<p>Едно<br />две</p>" },
        { "<p>Едно</p><!--more--><p>Две</p>", "<p>Едно</p><!--more--><p>Две</p>" },
        { "<p>Едно</p><p></p><p>Две</p>", "<p>Едно</p><p></p><p>Две</p>" },
        { "", "" },
    };

    [Theory]
    [MemberData(nameof(Dogovorat))]
    public void Vsichko_ot_redaktora_ostava(string otRedaktora, string vBazata) =>
        Assert.Equal(vBazata, HtmlSanitizer.Clean(otRedaktora));

    /// <summary>
    /// Прочетеното се връща при следващия запис, и когато човекът е сменил само
    /// името: второто чистене не бива да променя нищо.
    /// </summary>
    [Theory]
    [MemberData(nameof(Dogovorat))]
    public void Povtornoto_chistene_ne_promenya_nishto(string otRedaktora, string vBazata) =>
        Assert.Equal(vBazata, HtmlSanitizer.Clean(HtmlSanitizer.Clean(otRedaktora)));

    // --- style ------------------------------------------------------------------

    [Theory]
    [InlineData("position: fixed")]
    [InlineData("text-align: justify")]
    [InlineData("text-align: center !important")]
    [InlineData("text-align: url(//x)")]
    [InlineData("text-align")]
    [InlineData("text-align: center/**/")]
    [InlineData("padding-left: 41px")]
    [InlineData("padding-left: 200px")]
    [InlineData("padding-left: 0px")]
    [InlineData("padding-left: 40")]
    [InlineData("padding-left: calc(40px)")]
    [InlineData("color: #6b2f38")]
    [InlineData("background: url(javascript:alert(1))")]
    [InlineData("width: expression(alert(1))")]
    [InlineData(";;:;")]
    [InlineData("")]
    public void Nepoznatoto_v_stila_na_abzats_pada(string stil) =>
        Assert.Equal("<p>Текст</p>", HtmlSanitizer.Clean($"<p style=\"{stil}\">Текст</p>"));

    [Theory]
    [InlineData("red")]
    [InlineData("#12345")]
    [InlineData("#12345g")]
    [InlineData("#1234567")]
    [InlineData("#12345678")]
    [InlineData("#111111 !important")]
    [InlineData("var(--ink)")]
    [InlineData("url(//x)")]
    [InlineData("expression(alert(1))")]
    [InlineData("rgb(256, 0, 0)")]
    [InlineData("rgb(-1, 0, 0)")]
    [InlineData("rgb(1, 2)")]
    [InlineData("rgb(1, 2, 3, 4)")]
    [InlineData("rgba(1, 2, 3, 0.5)")]
    [InlineData("rgb(10%, 0%, 0%)")]
    [InlineData("rgb(١, ٢, ٣)")]
    [InlineData("transparent")]
    [InlineData("")]
    public void Span_bez_goden_tsvyat_pada_a_tekstat_ostava(string tsvyat) =>
        Assert.Equal(
            "<p>а б в</p>",
            HtmlSanitizer.Clean($"<p>а <span style=\"color: {tsvyat}\">б</span> в</p>"));

    [Theory]
    [InlineData("color:#ABC", "#aabbcc")]
    [InlineData("COLOR: #6B2F38", "#6b2f38")]
    [InlineData("color: rgb(107, 47, 56)", "#6b2f38")]
    [InlineData("color:RGB( 0,0 ,255 );", "#0000ff")]
    [InlineData("position: fixed; color: #111111; background: url(//x)", "#111111")]
    [InlineData("color: &#35;111111", "#111111")]
    public void Tsvetat_izliza_v_edin_vid(string stil, string tsvyat) =>
        Assert.Equal(
            $"<span style=\"color: {tsvyat};\">а</span>",
            HtmlSanitizer.Clean($"<span style=\"{stil}\">а</span>"));

    [Fact]
    public void Redat_v_stila_e_edin_i_sasht() =>
        Assert.Equal(
            "<p style=\"text-align: right; padding-left: 120px;\">а</p>",
            HtmlSanitizer.Clean("<p style=\"PADDING-LEFT:120PX;margin:0;Text-Align:RIGHT\">а</p>"));

    /// <summary>Кавичка в стойността не излиза от атрибута: той не се преписва.</summary>
    [Fact]
    public void Stilat_ne_izliza_ot_atributa_si() =>
        Assert.Equal(
            "<p>а</p>",
            HtmlSanitizer.Clean("<p style='text-align: \" onclick=\"alert(1)'>а</p>"));

    [Fact]
    public void Stil_varhu_drug_etiket_pada() =>
        Assert.Equal(
            "<ul><li><strong>а</strong></li></ul>",
            HtmlSanitizer.Clean(
                "<ul style=\"text-align: center\"><li style=\"padding-left: 40px\">"
                + "<strong style=\"color: #111111\">а</strong></li></ul>"));

    // --- span в span --------------------------------------------------------------

    [Fact]
    public void Padnaliyat_span_ne_zatvarya_vanshniya() =>
        Assert.Equal(
            "<span style=\"color: #111111;\">а б в</span>",
            HtmlSanitizer.Clean("<span style=\"color: #111111;\">а <span>б</span> в</span>"));

    [Fact]
    public void Dva_padnali_edin_v_drug_sashto_ne_go_zatvaryat() =>
        Assert.Equal(
            "<p><span style=\"color: #111111;\">а б в г</span> д</p>",
            HtmlSanitizer.Clean(
                "<p><span style=\"color: #111111;\">а <span>б <span class=\"x\">в</span></span> г</span> д</p>"));

    [Fact]
    public void Nezatvoren_padnal_span_ne_ostavya_sleda() =>
        Assert.Equal(
            "<p>а <strong>б</strong></p><p>в</p>",
            HtmlSanitizer.Clean("<p><span>а <strong>б</p><p>в</p>"));

    // --- „Прочети повече“ (Р197) ----------------------------------------------------

    [Theory]
    [InlineData("<!-- more -->")]
    [InlineData("<!--\n more\t-->")]
    [InlineData("<!--more-->")]
    public void Markerat_minava_i_s_intervali(string marker) =>
        Assert.Equal(
            "<p>а</p><!--more--><p>б</p>", HtmlSanitizer.Clean($"<p>а</p>{marker}<p>б</p>"));

    [Fact]
    public void Ostava_samo_parviyat_marker() =>
        Assert.Equal(
            "<p>а</p><!--more--><p>б</p><p>в</p>",
            HtmlSanitizer.Clean("<p>а</p><!--more--><p>б</p><!--more--><p>в</p>"));

    /// <summary>Вътре в списък сървърът не може да раздели текста, без да го счупи.</summary>
    [Fact]
    public void Marker_v_spisak_pada_i_ne_zaema_myastoto_na_sledvashtiya() =>
        Assert.Equal(
            "<ul><li>аб</li></ul><!--more--><p>в</p>",
            HtmlSanitizer.Clean("<ul><li>а<!--more-->б</li></ul><!--more--><p>в</p>"));

    [Theory]
    [InlineData("<!--more text-->")]
    [InlineData("<!--nomore-->")]
    [InlineData("<!--MORE-->")]
    [InlineData("<!--more--->")]
    [InlineData("<!--nextpage-->")]
    [InlineData("<!-->")]
    [InlineData("<!---->")]
    [InlineData("<!more>")]
    public void Vseki_drug_komentar_pada(string komentar) =>
        Assert.Equal("<p>а</p><p>б</p>", HtmlSanitizer.Clean($"<p>а</p>{komentar}<p>б</p>"));

    // --- rel ------------------------------------------------------------------------

    [Theory]
    [InlineData("//zlo.example/x")]
    [InlineData(" / /zlo.example/x")]
    [InlineData("/\\zlo.example/x")]
    [InlineData("http://parker.com")]
    [InlineData("mailto:info@pero.bg")]
    public void Vrazkata_navan_e_s_rel(string adres) =>
        Assert.EndsWith(
            " rel=\"nofollow noopener\">а</a>",
            HtmlSanitizer.Clean($"<a href=\"{adres}\">а</a>"),
            StringComparison.Ordinal);

    // --- Описанието на файл остава каквото е (Р190) -----------------------------------

    [Theory]
    [InlineData("<h1>а</h1>", "а")]
    [InlineData("<h2>а</h2>", "а")]
    [InlineData("<h5>а</h5>", "а")]
    [InlineData("<h6>а</h6>", "а")]
    [InlineData("<span style=\"color: #111111;\">а</span>", "а")]
    [InlineData("<p>а</p><hr>", "<p>а</p>")]
    [InlineData("<p>а</p><!--more--><p>б</p>", "<p>а</p><p>б</p>")]
    [InlineData("<p style=\"text-align: center;\">а</p>", "<p>а</p>")]
    public void Novoto_za_produkta_ne_vazhi_za_fayla(string vhod, string ochakvano) =>
        Assert.Equal(ochakvano, HtmlSanitizer.CleanFileDescription(vhod));
}
