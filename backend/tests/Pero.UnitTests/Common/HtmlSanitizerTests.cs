using Pero.Domain.Common;

namespace Pero.UnitTests.Common;

public class HtmlSanitizerTests
{
    [Fact]
    public void Razreshenite_etiketi_minavat()
    {
        var vhod = "<p>Писалка със <strong>златно перо</strong> и <em>лакиран</em> корпус.</p>"
            + "<h3>Писане</h3><ul><li>Перо 18K</li><li>Конвертор</li></ul>";

        Assert.Equal(vhod, HtmlSanitizer.Clean(vhod));
    }

    [Fact]
    public void Script_pada_zaedno_sas_sadarzhanieto_si()
    {
        var izhod = HtmlSanitizer.Clean("<p>Текст</p><script>alert(1)</script><p>Още</p>");

        // Важното е, че „alert(1)“ го няма и като ВИДИМ текст: ако падне само
        // етикетът, съдържанието остава на страницата.
        Assert.DoesNotContain("alert", izhod, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("script", izhod, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<p>Текст</p>", izhod, StringComparison.Ordinal);
        Assert.Contains("<p>Още</p>", izhod, StringComparison.Ordinal);
    }

    [Fact]
    public void Stil_i_iframe_padat_sas_sadarzhanieto()
    {
        var izhod = HtmlSanitizer.Clean(
            "<style>p{display:none}</style><p>Видимо</p><iframe src=\"//x\">резерва</iframe>");

        Assert.Equal("<p>Видимо</p>", izhod);
    }

    [Fact]
    public void Sabitiynite_atributi_padat_a_etiketat_ostava()
    {
        var izhod = HtmlSanitizer.Clean("<p onclick=\"alert(1)\">Текст</p>");

        Assert.Equal("<p>Текст</p>", izhod);
    }

    [Fact]
    public void Javascript_adres_pada_a_tekstat_ostava()
    {
        var izhod = HtmlSanitizer.Clean("<a href=\"javascript:alert(1)\">Натисни</a>");

        Assert.DoesNotContain("javascript", izhod, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Натисни", izhod, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("&#106;avascript:alert(1)")]
    [InlineData("java\tscript:alert(1)")]
    [InlineData("JaVaScRiPt:alert(1)")]
    [InlineData("data:text/html;base64,PHNjcmlwdD4=")]
    [InlineData("vbscript:msgbox(1)")]
    public void Zaobikalkite_na_javascript_adres_ne_minavat(string adres)
    {
        var izhod = HtmlSanitizer.Clean("<a href=\"" + adres + "\">Натисни</a>");

        // Проверката е върху ДЕКОДИРАНИЯ адрес и без бели знаци: браузърът
        // чете „&#106;avascript:“ и „java\tscript:“ като javascript.
        Assert.DoesNotContain("href", izhod, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("https://parker.com/sonnet")]
    [InlineData("http://parker.com")]
    [InlineData("mailto:info@pero.bg")]
    public void Dobrite_adresi_minavat_s_nofollow(string adres)
    {
        // Връзката води навън: `noopener` затваря достъпа до прозореца,
        // `nofollow` не предава класиране на чужда страница.
        Assert.Equal(
            "<a href=\"" + adres + "\" rel=\"nofollow noopener\">Виж</a>",
            HtmlSanitizer.Clean("<a href=\"" + adres + "\">Виж</a>"));
    }

    [Theory]
    [InlineData("/produkt/parker-sonnet")]
    [InlineData("#specifikacii")]
    public void Vatreshnite_adresi_minavat_bez_rel(string adres)
    {
        // Нашите страници: с `nofollow` магазинът казва на Google да не ги следва.
        Assert.Equal(
            "<a href=\"" + adres + "\">Виж</a>",
            HtmlSanitizer.Clean("<a href=\"" + adres + "\">Виж</a>"));
    }

    [Fact]
    public void Nepoznat_etiket_pada_a_sadarzhanieto_ostava()
    {
        var izhod = HtmlSanitizer.Clean("<div class=\"x\">Текст <span>вътре</span></div>");

        Assert.Equal("Текст вътре", izhod);
    }

    [Fact]
    public void Nezatvoren_etiket_se_zatvarya()
    {
        var izhod = HtmlSanitizer.Clean("<p>Начало <strong>дебело");

        Assert.Equal("<p>Начало <strong>дебело</strong></p>", izhod);
    }

    [Fact]
    public void Zatvaryasht_bez_otvaryasht_pada()
    {
        var izhod = HtmlSanitizer.Clean("Текст</p></strong>");

        Assert.Equal("Текст", izhod);
    }

    [Fact]
    public void Prepletenite_etiketi_se_zatvaryat_v_reda_si()
    {
        var izhod = HtmlSanitizer.Clean("<p><strong>Дебело</p>");

        // `</p>` затваря и останалото отворено вътре — инак изходът носи
        // `<strong>`, който оцветява цялата страница след себе си.
        Assert.Equal("<p><strong>Дебело</strong></p>", izhod);
    }

    [Fact]
    public void Entitetite_ne_se_udvoyavat()
    {
        var izhod = HtmlSanitizer.Clean("<p>Parker &amp; Waterman</p>");

        Assert.Equal("<p>Parker &amp; Waterman</p>", izhod);
    }

    [Fact]
    public void Malko_po_kato_znak_ne_chupi_razbora()
    {
        var izhod = HtmlSanitizer.Clean("<p>Дължина 3 < 5 см</p>");

        Assert.Equal("<p>Дължина 3 &lt; 5 см</p>", izhod);
    }

    [Fact]
    public void Vgraden_etiket_v_etiket_ne_ostavya_script()
    {
        // Класическото заобикаляне на „махни script“: при махане на вътрешния
        // етикет остатъкът се слепва в нов `<script>`. Бял списък, който
        // ПРЕПИСВА наново, няма как да го произведе.
        var izhod = HtmlSanitizer.Clean("<scr<script>ipt>alert(1)</script>");

        Assert.DoesNotContain("<script", izhod, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("alert", izhod, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Br_se_zapisva_zatvoren()
    {
        var izhod = HtmlSanitizer.Clean("<p>Ред<br>Втори ред</p>");

        Assert.Equal("<p>Ред<br />Втори ред</p>", izhod);
    }

    [Fact]
    public void Komentarite_padat()
    {
        var izhod = HtmlSanitizer.Clean("<p>Текст</p><!-- бележка от вноса --><p>Още</p>");

        Assert.Equal("<p>Текст</p><p>Още</p>", izhod);
    }

    [Fact]
    public void Prazniyat_vhod_vrashta_prazen_niz()
    {
        Assert.Equal(string.Empty, HtmlSanitizer.Clean(null));
        Assert.Equal(string.Empty, HtmlSanitizer.Clean("   "));
    }

    [Fact]
    public void Dalbokata_vlozhenost_ne_izcherpva_pametta()
    {
        var vhod = string.Concat(Enumerable.Repeat("<ul><li>", 200)) + "дълбоко";

        var izhod = HtmlSanitizer.Clean(vhod);

        // Таванът е 20: изходът носи най-много толкова отворени етикета, а
        // функцията връща, вместо да расте с входа.
        Assert.Contains("дълбоко", izhod, StringComparison.Ordinal);
        Assert.True(
            izhod.Split("<li>").Length - 1 <= 20,
            "otvoreni li: " + (izhod.Split("<li>").Length - 1));
    }

    [Fact]
    public void Golemite_bukvi_v_etiketa_ne_zaobikalyat_beliya_spisak()
    {
        var izhod = HtmlSanitizer.Clean("<P>Текст</P><SCRIPT>alert(1)</SCRIPT>");

        Assert.Equal("<p>Текст</p>", izhod);
    }

    // --- Описанието на файл (Р190) ---------------------------------------------

    [Theory]
    [InlineData("<ins>ново</ins>")]
    [InlineData("<code>SKU-1</code>")]
    public void Dva_ot_etiketite_sa_samo_za_fayla(string vhod)
    {
        // Снимката беше третият (Р190), но с „Добавяне на файл“ (Р227) тя
        // влезе и в описанията на продукта.
        Assert.Equal(vhod, HtmlSanitizer.CleanFileDescription(vhod));

        // Описанието на продукта остава със своя списък: `Clean` не бива да се
        // разшири заедно с този.
        var zaProdukt = HtmlSanitizer.Clean(vhod);

        Assert.DoesNotContain("<", zaProdukt, StringComparison.Ordinal);
    }

    // --- Снимка в описанието на продукта (Р227) ---------------------------

    [Fact]
    public void Snimkata_veche_e_i_za_produkta()
    {
        var vhod = "<img src=\"/media/1/gallery\" alt=\"Перо\" />";

        Assert.Equal(vhod, HtmlSanitizer.Clean(vhod));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("&#106;avascript:alert(1)")]
    [InlineData("data:image/svg+xml;base64,PHN2Zz4=")]
    [InlineData("snimka.jpg")]
    [InlineData("")]
    public void Snimka_s_losh_adres_pada_tsyalata_i_pri_produkta(string adres)
    {
        // Същата проверка на адреса като при описанията на файл: лошата
        // снимка пада ЦЯЛАТА, защото без адрес тя е счупена картинка.
        Assert.Equal(
            "<p>Преди  след</p>",
            HtmlSanitizer.Clean("<p>Преди <img src=\"" + adres + "\" alt=\"Перо\"> след</p>"));
    }

    [Fact]
    public void Snimkata_na_produkta_ostava_samo_s_adres_i_tekst()
    {
        // `onerror` и останалите атрибути падат; редакторът пише само `src` и `alt`.
        Assert.Equal(
            "<img src=\"/media/1/gallery\" alt=\"Перо\" />",
            HtmlSanitizer.Clean(
                "<IMG onerror=\"alert(1)\" alt=\"Перо\" src=\"/media/1/gallery\" class=x>"));
    }

    [Theory]
    [InlineData("<blockquote>Цитат</blockquote>")]
    [InlineData("<del>старо</del>")]
    public void Tsitatat_i_zachertanoto_sa_i_za_dvete(string vhod)
    {
        Assert.Equal(vhod, HtmlSanitizer.CleanFileDescription(vhod));
        Assert.Equal(vhod, HtmlSanitizer.Clean(vhod));
    }

    [Fact]
    public void Desette_etiketa_na_produkta_vazhat_i_za_fayla()
    {
        var vhod = "<h3>Перо</h3><h4>Писец</h4><p>Със <strong>злато</strong> и <em>лак</em><br />"
            + "<a href=\"/marka/pero\">виж</a></p>"
            + "<ul><li>едно</li></ul><ol><li>две</li></ol>";

        Assert.Equal(vhod, HtmlSanitizer.CleanFileDescription(vhod));
        Assert.Equal(vhod, HtmlSanitizer.Clean(vhod));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("&#106;avascript:alert(1)")]
    [InlineData("java\tscript:alert(1)")]
    [InlineData("data:image/svg+xml;base64,PHN2Zz4=")]
    [InlineData("mailto:info@pero.bg")]
    [InlineData("#gore")]
    [InlineData("snimka.jpg")]
    [InlineData("")]
    [InlineData("   ")]
    public void Snimka_s_losh_adres_pada_tsyalata(string adres)
    {
        Assert.Equal(
            "<p>Преди  след</p>",
            HtmlSanitizer.CleanFileDescription(
                "<p>Преди <img src=\"" + adres + "\" alt=\"Перо\"> след</p>"));
    }

    [Fact]
    public void Snimka_bez_adres_pada()
    {
        Assert.Equal("Текст", HtmlSanitizer.CleanFileDescription("<img alt=\"Перо\">Текст"));
    }

    [Theory]
    [InlineData("https://pero.bg/a.jpg")]
    [InlineData("http://pero.bg/a.jpg")]
    [InlineData("/media/1")]
    public void Snimka_s_dobar_adres_ostava_samo_s_adres_i_tekst(string adres)
    {
        Assert.Equal(
            "<img src=\"" + adres + "\" alt=\"Перо\" />",
            HtmlSanitizer.CleanFileDescription(
                "<IMG onerror=\"alert(1)\" alt=\"Перо\" style=\"width:1px\" src=\"" + adres + "\" class=x>"));
    }

    [Fact]
    public void Tekstat_na_snimkata_ne_izliza_ot_atributa_si()
    {
        // Единичните кавички отвън пускат двойни вътре: изписани както са, те
        // биха затворили атрибута и `onerror` би станал истински.
        var izhod = HtmlSanitizer.CleanFileDescription(
            "<img src='/media/1' alt='\" onerror=\"alert(1)'>");

        Assert.Equal(
            "<img src=\"/media/1\" alt=\"&quot; onerror=&quot;alert(1)\" />", izhod);
    }

    [Fact]
    public void Snimka_bez_tekst_poluchava_prazen()
    {
        Assert.Equal(
            "<img src=\"/media/1\" alt=\"\" />",
            HtmlSanitizer.CleanFileDescription("<img src=\"/media/1\">"));
    }
}
