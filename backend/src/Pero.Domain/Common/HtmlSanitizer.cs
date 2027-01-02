using System.Net;
using System.Text;
using Pero.Domain.Blog;

namespace Pero.Domain.Common;

/// <summary>
/// Изчиства двете описания на продукта до ограничен набор от етикети (решения
/// Р46 и Р198). Описанието на файл минава през същия разбор, но със свой списък
/// (Р190).
///
/// **Какво пази и какво не.** Първата защита не е тук, а в правата: описание
/// пише само влязъл управител или администратор. Този изчистител пази от
/// другото — от копиране от страницата на производителя, което довлича
/// брояч, iframe или `onclick`, без човекът да го види. Затова работи като
/// БЯЛ списък: не маха познатото лошо, а преписва наново само познатото добро.
///
/// Разликата е съществена. „Махни `script`“ се заобикаля — с `&lt;scr&lt;script&gt;ipt&gt;`,
/// с главни букви, с нов етикет, който никой не е предвидил. Преписването
/// наново няма как да пропусне нещо: всичко, което разборът не разпознава,
/// просто не влиза в изхода.
///
/// Съдържанието на `script`, `style` и подобните пада ЗАЕДНО с етикета. Инак
/// `&lt;script&gt;alert(1)&lt;/script&gt;` би останал като видим текст „alert(1)“.
///
/// Адресите в `a` минават през проверка: само `http`, `https`, `mailto` и
/// относителен път. `javascript:` е класическият начин връзка да изпълни код.
///
/// Списъкът на продукта е точно онова, което редакторът в панела може да
/// произведе (Р196). Разшириш ли единия, разшири и другия: иначе човекът вижда
/// на екрана нещо, което записът тихо маха.
/// </summary>
public static class HtmlSanitizer
{
    /// <summary>Етикетите, които важат и за продукта, и за файла.</summary>
    private static readonly string[] Obshti =
        ["p", "br", "strong", "em", "ul", "ol", "li", "a", "h3", "h4"];

    /// <summary>
    /// Описанията на продукта (Р46, Р196): общите и онова, за което има бутон в
    /// лентата на редактора. Снимката влезе с „Добавяне на файл“ (Р227) и
    /// минава през същата проверка на адреса като при описанията на файл.
    /// </summary>
    private static readonly HashSet<string> RazresheniZaProdukt =
        new(Obshti, StringComparer.OrdinalIgnoreCase)
        {
            "h1", "h2", "h5", "h6", "blockquote", "del", "hr", Span, Snimka,
        };

    /// <summary>
    /// Описанието на файл в библиотеката (Р190): общите и още пет, колкото бутони
    /// има над полето му. Не се строи от списъка на продукта, за да не се
    /// разширява заедно с него.
    /// </summary>
    private static readonly HashSet<string> RazresheniZaFayl =
        new(Obshti, StringComparer.OrdinalIgnoreCase)
        {
            "blockquote", "del", "ins", "code", Snimka,
        };

    /// <summary>
    /// Статията в блога (Р196, задача „Блог“, 1.3): продуктовият списък без
    /// `h1` — заглавие 1 е заглавието на статията — плюс трите етикета на
    /// блоковете. Строи се от общите, не от списъка на продукта, за да не се
    /// разширява заедно с него.
    /// </summary>
    private static readonly HashSet<string> RazresheniZaBlog =
        new(Obshti, StringComparer.OrdinalIgnoreCase)
        {
            "h2", "h5", "h6", "blockquote", "del", "hr", Span, Snimka, Div, Figura, "figcaption",

            // Таблицата и „Въпрос с отговор“ (довършване, 5.1) — само в блога.
            Tablitsa, "tbody", "tr", "th", "td", Razgavane, Vapros,
        };

    /// <summary>
    /// Блоковете на статията, чийто паднал над тавана на влагането етикет се помни
    /// като паднал: иначе затварящият му етикет затваря външния блок (1.3, 5.1).
    /// </summary>
    private static readonly HashSet<string> BlokoveSPametNadTavana = new(StringComparer.Ordinal)
    {
        Div, Figura, Tablitsa, "tbody", "tr", "th", "td", Razgavane, Vapros,
    };

    /// <summary>
    /// Класовете на снимка с размер и място (5.1): `snimka`, после ширината
    /// (`--75`, `--50`, `--33`), после мястото (`--sreda`, `--dyasno`) — в този
    /// ред. Друга комбинация не е снимка и фигурата пада; `img` вътре остава.
    /// </summary>
    private static readonly HashSet<string> KlasoveNaSnimka = NapraviKlasoveNaSnimka();

    private static HashSet<string> NapraviKlasoveNaSnimka()
    {
        var klasove = new HashSet<string>(StringComparer.Ordinal);

        foreach (var shirina in new[] { string.Empty, " snimka--75", " snimka--50", " snimka--33" })
        {
            foreach (var myasto in new[] { string.Empty, " snimka--sreda", " snimka--dyasno" })
            {
                klasove.Add("snimka" + shirina + myasto);
            }
        }

        return klasove;
    }

    private const string Tablitsa = "table";

    private const string Razgavane = "details";

    private const string Vapros = "summary";

    /// <summary>Петте разпределения на колоните (1.3).</summary>
    private static readonly HashSet<string> Razpredeleniya = new(StringComparer.Ordinal)
    {
        "50-50", "33-66", "66-33", "33-33-33", "25-50-25",
    };

    private const string Div = "div";

    private const string Figura = "figure";

    /// <summary>
    /// „Прочети повече“ (Р197): както в WordPress, коментар в самия текст.
    /// </summary>
    public const string ReadMoreMarker = "<!--more-->";

    private const string Snimka = "img";

    private const string Span = "span";

    /// <summary>Етикети без затварящ. Стекът не ги помни.</summary>
    private static readonly HashSet<string> Prazni = new(StringComparer.OrdinalIgnoreCase)
    {
        "br", "hr",
    };

    /// <summary>
    /// Етикети, чието СЪДЪРЖАНИЕ също пада. Разборът прескача до затварящия
    /// им етикет и не пише нищо оттам.
    /// </summary>
    private static readonly HashSet<string> SPadashtoSadarzhanie =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "script", "style", "iframe", "object", "embed", "svg", "math",
            "template", "noscript", "title", "head",
        };

    /// <summary>
    /// Таван на вложеността. Не е ограничение на смисъла — списък в списък в
    /// списък е двайсет пъти повече, отколкото описание на писалка иска — а
    /// предпазител срещу вход, направен да изчерпи паметта.
    /// </summary>
    private const int MaxVlozhenost = 20;

    /// <summary>Отворен етикет. Падналият не е в изхода, но си чака затварящия.</summary>
    private readonly record struct Otvoren(string Ime, bool Padnal);

    /// <summary>
    /// Стекът на отворените етикети, който брои и отворените въпроси (`summary`).
    /// Проверката „вътре ли сме във въпрос“ е при всеки отварящ етикет на статията;
    /// обхождане на стека там би правило записа квадратичен спрямо падналите
    /// етикети, които се помнят и над тавана (прегледът).
    /// </summary>
    private sealed class OtvoreniEtiketi : Stack<Otvoren>
    {
        public int Vaprosi { get; private set; }

        public new void Push(Otvoren etiket)
        {
            if (etiket.Ime == Vapros && !etiket.Padnal)
            {
                Vaprosi++;
            }

            base.Push(etiket);
        }

        public new Otvoren Pop()
        {
            var etiket = base.Pop();

            if (etiket.Ime == Vapros && !etiket.Padnal)
            {
                Vaprosi--;
            }

            return etiket;
        }
    }

    /// <summary>Описанието и краткото описание на продукта (Р46, Р196, Р198).</summary>
    public static string Clean(string? vhod) =>
        Clean(vhod, RazresheniZaProdukt, zaProdukt: true, zaBlog: false);

    /// <summary>
    /// Описанието на файл в библиотеката (Р190). Без `style` и без „Прочети
    /// повече“: в неговото поле няма бутони за тях.
    /// </summary>
    public static string CleanFileDescription(string? vhod) =>
        Clean(vhod, RazresheniZaFayl, zaProdukt: false, zaBlog: false);

    /// <summary>
    /// Текстът на статия (задача „Блог“, 1.3): каквото редакторът на блога
    /// произвежда, това се пази, буква по буква. `style` и „Прочети повече“
    /// важат както при продукта; `class` и `data-*` на блоковете НЕ се
    /// преписват, а се пишат наново от познатите стойности, както `HtmlStyle`.
    /// Влагането не се проверява: списъкът остава плосък, а структурата я пази
    /// редакторът — самотна колона е безвредна.
    /// </summary>
    public static string CleanBlog(string? vhod) =>
        Clean(vhod, RazresheniZaBlog, zaProdukt: true, zaBlog: true);

    private static string Clean(string? vhod, HashSet<string> razresheni, bool zaProdukt, bool zaBlog)
    {
        if (string.IsNullOrWhiteSpace(vhod))
        {
            return string.Empty;
        }

        var izhod = new StringBuilder(vhod.Length);
        var otvoreni = new OtvoreniEtiketi();
        var imaMarker = false;
        var nomer = 0;

        while (nomer < vhod.Length)
        {
            var znak = vhod[nomer];

            if (znak != '<')
            {
                // Текст до следващия етикет. Декодира се и се кодира наново,
                // за да не стане `&amp;` на `&amp;amp;` при второ минаване.
                var kray = vhod.IndexOf('<', nomer);

                if (kray < 0)
                {
                    kray = vhod.Length;
                }

                var tekst = vhod[nomer..kray];

                izhod.Append(WebUtility.HtmlEncode(WebUtility.HtmlDecode(tekst)));
                nomer = kray;

                continue;
            }

            // Коментар, DOCTYPE, CDATA — пада цялото. Единственото изключение е
            // „Прочети повече“ (Р197): само първият маркер и само на най-горното
            // ниво, защото магазинът дели текста на него.
            if (nomer + 1 < vhod.Length && vhod[nomer + 1] == '!')
            {
                var sled = SledKomentar(vhod, nomer);

                if (zaProdukt
                    && !imaMarker
                    && otvoreni.All(etiket => etiket.Padnal)
                    && EMarker(vhod.AsSpan(nomer, sled - nomer)))
                {
                    izhod.Append(ReadMoreMarker);
                    imaMarker = true;
                }

                nomer = sled;

                continue;
            }

            if (nomer + 1 < vhod.Length && vhod[nomer + 1] == '/')
            {
                nomer = ZatvaryashtEtiket(vhod, nomer, izhod, otvoreni, razresheni);

                continue;
            }

            if (nomer + 1 < vhod.Length && char.IsAsciiLetter(vhod[nomer + 1]))
            {
                nomer = zaBlog && VVapros(otvoreni)
                    ? EtiketVVapros(vhod, nomer, otvoreni)
                    : OtvaryashtEtiket(vhod, nomer, izhod, otvoreni, razresheni, zaProdukt, zaBlog);

                continue;
            }

            // „<“ като знак, не като етикет: „3 < 5“.
            izhod.Append("&lt;");
            nomer++;
        }

        // Незатворените се затварят, за да не изтече форматирането в
        // останалата страница.
        while (otvoreni.Count > 0)
        {
            Zatvori(otvoreni.Pop(), izhod);
        }

        return izhod.ToString().Trim();
    }

    /// <summary>Вътре ли сме в `summary` на „Въпрос с отговор“ (и той не е паднал).</summary>
    private static bool VVapros(OtvoreniEtiketi otvoreni) => otvoreni.Vaprosi > 0;

    /// <summary>
    /// В `summary` няма форматиране (5.1): всеки етикет вътре пада, текстът остава.
    /// Помни се като паднал — иначе затварящият му би затворил външен блок със
    /// същото име (`div` в `summary` би затворил колоната). Съдържанието на
    /// `script` и подобните пада цяло, както навсякъде.
    /// </summary>
    private static int EtiketVVapros(string vhod, int nachalo, OtvoreniEtiketi otvoreni)
    {
        var sled = ImeNaEtiket(vhod, nachalo + 1, out var ime);

        if (SPadashtoSadarzhanie.Contains(ime))
        {
            return SledPadashtoSadarzhanie(vhod, sled, ime);
        }

        RazboriAtributi(vhod, sled, out var prodalzhava, out var razvalen);

        if (!razvalen && !Prazni.Contains(ime) && !Sashtiyat(ime, Snimka))
        {
            otvoreni.Push(new Otvoren(ime.ToLowerInvariant(), Padnal: true));
        }

        return prodalzhava;
    }

    private static void Zatvori(Otvoren etiket, StringBuilder izhod)
    {
        if (!etiket.Padnal)
        {
            izhod.Append("</").Append(etiket.Ime).Append('>');
        }
    }

    private static bool EMarker(ReadOnlySpan<char> komentar) =>
        komentar.Length > "<!---->".Length
        && komentar.StartsWith("<!--", StringComparison.Ordinal)
        && komentar.EndsWith("-->", StringComparison.Ordinal)
        && komentar[4..^3].Trim().Equals("more", StringComparison.Ordinal);

    private static int SledKomentar(string vhod, int nachalo)
    {
        if (vhod.AsSpan(nachalo).StartsWith("<!--", StringComparison.Ordinal))
        {
            var kray = vhod.IndexOf("-->", nachalo, StringComparison.Ordinal);

            return kray < 0 ? vhod.Length : kray + 3;
        }

        var ugalnik = vhod.IndexOf('>', nachalo);

        return ugalnik < 0 ? vhod.Length : ugalnik + 1;
    }

    private static int ZatvaryashtEtiket(
        string vhod,
        int nachalo,
        StringBuilder izhod,
        OtvoreniEtiketi otvoreni,
        HashSet<string> razresheni)
    {
        var sled = ImeNaEtiket(vhod, nachalo + 2, out var ime);

        if (ime.Length == 0)
        {
            return nachalo + 2;
        }

        var ugalnik = vhod.IndexOf('>', sled);
        var prodalzhava = ugalnik < 0 ? vhod.Length : ugalnik + 1;

        if (!razresheni.Contains(ime) || !otvoreni.Any(etiket => Sashtiyat(etiket.Ime, ime)))
        {
            // Затварящ без отварящ. Пада — инак изходът носи етикет, който
            // затваря нещо в страницата наоколо.
            return prodalzhava;
        }

        // Затваря и всичко, останало отворено вътре: `<p><strong>…</p>`.
        while (otvoreni.Count > 0)
        {
            var otgore = otvoreni.Pop();

            Zatvori(otgore, izhod);

            if (Sashtiyat(otgore.Ime, ime))
            {
                break;
            }
        }

        return prodalzhava;
    }

    private static int OtvaryashtEtiket(
        string vhod,
        int nachalo,
        StringBuilder izhod,
        OtvoreniEtiketi otvoreni,
        HashSet<string> razresheni,
        bool zaProdukt,
        bool zaBlog)
    {
        var sled = ImeNaEtiket(vhod, nachalo + 1, out var ime);

        if (SPadashtoSadarzhanie.Contains(ime))
        {
            return SledPadashtoSadarzhanie(vhod, sled, ime);
        }

        var atributi = RazboriAtributi(vhod, sled, out var prodalzhava, out var razvalen);

        if (razvalen)
        {
            // Етикет, който не се затваря: `<scr<script>`. Разборът се връща
            // на мястото, където е видял следващото „<“, вместо да приеме
            // нещо недоразбрано.
            return prodalzhava;
        }

        if (!razresheni.Contains(ime))
        {
            // Етикетът пада, съдържанието му остава: `<div>текст</div>` става
            // „текст“. Загуба на форматиране, не на съдържание.
            return prodalzhava;
        }

        if (Sashtiyat(ime, Snimka))
        {
            DobaviSnimka(atributi, izhod);

            return prodalzhava;
        }

        if (Prazni.Contains(ime))
        {
            izhod.Append('<').Append(ime.ToLowerInvariant()).Append(" />");

            return prodalzhava;
        }

        if (otvoreni.Count >= MaxVlozhenost)
        {
            // Блогът: паднал над тавана блок (`div`, `figure`, таблицата,
            // „Въпрос с отговор“) се помни като паднал — иначе затварящият му етикет
            // затваря външния блок (1.3, 5.1). Другите етикети (и описанията на
            // продукта) — както досега.
            if (zaBlog && BlokoveSPametNadTavana.Contains(ime.ToLowerInvariant()))
            {
                otvoreni.Push(new Otvoren(ime.ToLowerInvariant(), Padnal: true));
            }

            return prodalzhava;
        }

        ime = ime.ToLowerInvariant();

        if (zaBlog && ime is Div or Figura)
        {
            var blok = BlokNaStatiya(ime, atributi);

            // Непознатият блок пада, съдържанието му остава. Помни се като
            // паднал, както `span` без цвят: иначе затварящият му етикет би
            // затворил външния блок — чужд `div` би затворил колоната.
            if (blok is not null)
            {
                izhod.Append(blok);
            }

            otvoreni.Push(new Otvoren(ime, Padnal: blok is null));

            return prodalzhava;
        }

        // Таблицата и „Въпрос с отговор“ (5.1): класът се пише винаги наново, а
        // всеки друг атрибут пада — `colspan`, `width`, `open`, `style`, `on…`.
        if (zaBlog && ime is Tablitsa or Razgavane)
        {
            izhod.Append(ime == Tablitsa ? "<table class=\"tablitsa\">" : "<details class=\"razgavane\">");
            otvoreni.Push(new Otvoren(ime, Padnal: false));

            return prodalzhava;
        }

        // Бутонът е абзац с клас (1.3). Непознат клас пада, абзацът остава; на
        // бутона подравняване няма — той е блок сам по себе си.
        var buton = zaBlog && ime == "p" && Izravneno(atributi.GetValueOrDefault("class")) == "buton";

        var stil = zaProdukt && !buton
            ? HtmlStyle.Clean(ime, WebUtility.HtmlDecode(atributi.GetValueOrDefault("style")))
            : null;

        if (ime == Span && stil is null)
        {
            // Без цвят `span` не значи нищо. Помни се като паднал: иначе неговият
            // затварящ етикет би затворил външния, който има цвят.
            otvoreni.Push(new Otvoren(ime, Padnal: true));

            return prodalzhava;
        }

        izhod.Append('<').Append(ime);

        if (buton)
        {
            izhod.Append(" class=\"buton\"");
        }

        if (stil is not null)
        {
            izhod.Append(" style=\"").Append(stil).Append('"');
        }

        if (ime == "a"
            && atributi.TryGetValue("href", out var adres)
            && BezopasenAdres(adres))
        {
            izhod.Append(" href=\"")
                .Append(WebUtility.HtmlEncode(WebUtility.HtmlDecode(adres)))
                .Append('"');

            // Навън: `noopener` затваря достъпа до прозореца, `nofollow` не
            // предава класиране на чужда страница. Към нашите страници няма
            // `rel`: с него магазинът би казал на Google да не ги следва.
            if (!EVatreshen(adres))
            {
                izhod.Append(" rel=\"nofollow noopener\"");
            }
        }

        izhod.Append('>');
        otvoreni.Push(new Otvoren(ime, Padnal: false));

        return prodalzhava;
    }

    private static bool Sashtiyat(string edno, string drugo) =>
        string.Equals(edno, drugo, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Отварящият етикет на блок от статията, написан наново, или `null` за
    /// непознат. Стойностите се сравняват след декодиране и изравняване на
    /// интервалите; в изхода влиза само познатото, никога входът.
    /// </summary>
    private static string? BlokNaStatiya(string ime, Dictionary<string, string> atributi)
    {
        var klas = Izravneno(atributi.GetValueOrDefault("class"));

        if (ime == Figura)
        {
            // Снимка, с размер и място или без тях (5.1): пише се познатият низ.
            if (KlasoveNaSnimka.Contains(klas))
            {
                return $"<figure class=\"{klas}\">";
            }

            return klas == "video"
                && BlogVideo.Razberi(Izravneno(atributi.GetValueOrDefault("data-video"))) is { } video
                ? $"<figure class=\"video\" data-video=\"{video.Sayt}:{video.Id}\">"
                : null;
        }

        switch (klas)
        {
            case "kolona":
                return "<div class=\"kolona\">";

            case "galeriya":
                return "<div class=\"galeriya\">";

            case "razgavane__tyalo":
                return "<div class=\"razgavane__tyalo\">";

            case "produkt-blok":
                return Guid.TryParse(Izravneno(atributi.GetValueOrDefault("data-produkt")), out var produkt)
                    ? $"<div class=\"produkt-blok\" data-produkt=\"{produkt:D}\">"
                    : null;
        }

        const string Koloni = "koloni koloni--";

        return klas.StartsWith(Koloni, StringComparison.Ordinal) && Razpredeleniya.Contains(klas[Koloni.Length..])
            ? $"<div class=\"{klas}\">"
            : null;
    }

    /// <summary>Декодирано, с по един интервал между думите и без интервали в краищата.</summary>
    private static string Izravneno(string? stoynost) =>
        string.Join(
            ' ',
            WebUtility.HtmlDecode(stoynost ?? string.Empty)
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// Снимката излиза само с адреса и текста си. При лош адрес пада цялата:
    /// без него тя е счупена картинка.
    /// </summary>
    private static void DobaviSnimka(Dictionary<string, string> atributi, StringBuilder izhod)
    {
        if (!atributi.TryGetValue("src", out var adres) || !BezopasenAdresNaSnimka(adres))
        {
            return;
        }

        izhod.Append("<img src=\"")
            .Append(WebUtility.HtmlEncode(WebUtility.HtmlDecode(adres)))
            .Append("\" alt=\"")
            .Append(WebUtility.HtmlEncode(
                WebUtility.HtmlDecode(atributi.GetValueOrDefault("alt", string.Empty))))
            .Append("\" />");
    }

    private static int SledPadashtoSadarzhanie(string vhod, int sled, string ime)
    {
        var zatvarya = "</" + ime;
        var kray = vhod.IndexOf(zatvarya, sled, StringComparison.OrdinalIgnoreCase);

        if (kray < 0)
        {
            return vhod.Length;
        }

        var ugalnik = vhod.IndexOf('>', kray);

        return ugalnik < 0 ? vhod.Length : ugalnik + 1;
    }

    private static int ImeNaEtiket(string vhod, int nachalo, out string ime)
    {
        var nomer = nachalo;

        while (nomer < vhod.Length && (char.IsAsciiLetterOrDigit(vhod[nomer]) || vhod[nomer] == '-'))
        {
            nomer++;
        }

        ime = vhod[nachalo..nomer];

        return nomer;
    }

    /// <summary>
    /// Разбира атрибутите до затварящото „&gt;“. `razvalen` става вярно,
    /// когато срещне ново „&lt;“ преди затварянето — тогава етикетът не е
    /// етикет и разборът продължава оттам.
    /// </summary>
    private static Dictionary<string, string> RazboriAtributi(
        string vhod,
        int nachalo,
        out int prodalzhava,
        out bool razvalen)
    {
        var atributi = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var nomer = nachalo;

        razvalen = false;

        while (nomer < vhod.Length)
        {
            var znak = vhod[nomer];

            if (znak == '>')
            {
                prodalzhava = nomer + 1;

                return atributi;
            }

            if (znak == '<')
            {
                razvalen = true;
                prodalzhava = nomer;

                return atributi;
            }

            if (char.IsWhiteSpace(znak) || znak == '/')
            {
                nomer++;

                continue;
            }

            var sledIme = ImeNaAtribut(vhod, nomer, out var ime);

            if (ime.Length == 0)
            {
                nomer++;

                continue;
            }

            nomer = sledIme;

            while (nomer < vhod.Length && char.IsWhiteSpace(vhod[nomer]))
            {
                nomer++;
            }

            if (nomer < vhod.Length && vhod[nomer] == '=')
            {
                nomer = Stoynost(vhod, nomer + 1, out var stoynost);
                atributi[ime] = stoynost;
            }
            else
            {
                atributi[ime] = string.Empty;
            }
        }

        prodalzhava = vhod.Length;

        return atributi;
    }

    private static int ImeNaAtribut(string vhod, int nachalo, out string ime)
    {
        var nomer = nachalo;

        while (nomer < vhod.Length
            && !char.IsWhiteSpace(vhod[nomer])
            && vhod[nomer] != '='
            && vhod[nomer] != '>'
            && vhod[nomer] != '<'
            && vhod[nomer] != '/')
        {
            nomer++;
        }

        ime = vhod[nachalo..nomer];

        return nomer;
    }

    private static int Stoynost(string vhod, int nachalo, out string stoynost)
    {
        var nomer = nachalo;

        while (nomer < vhod.Length && char.IsWhiteSpace(vhod[nomer]))
        {
            nomer++;
        }

        if (nomer >= vhod.Length)
        {
            stoynost = string.Empty;

            return vhod.Length;
        }

        var kavichka = vhod[nomer];

        if (kavichka is '"' or '\'')
        {
            var kray = vhod.IndexOf(kavichka, nomer + 1);

            if (kray < 0)
            {
                stoynost = vhod[(nomer + 1)..];

                return vhod.Length;
            }

            stoynost = vhod[(nomer + 1)..kray];

            return kray + 1;
        }

        var sled = nomer;

        while (sled < vhod.Length
            && !char.IsWhiteSpace(vhod[sled])
            && vhod[sled] != '>'
            && vhod[sled] != '<')
        {
            sled++;
        }

        stoynost = vhod[nomer..sled];

        return sled;
    }

    /// <summary>
    /// Разрешените схеми. Проверява се върху ДЕКОДИРАНИЯ адрес: „&amp;#106;avascript:“
    /// е същото като „javascript:“ за браузъра, но не и за просто сравнение.
    /// Белите знаци падат, защото „java\tscript:“ също минава в браузър.
    /// </summary>
    private static bool BezopasenAdres(string adres)
    {
        var izchisten = Izchisten(adres);

        return OtMrezhataIliPat(izchisten)
            || izchisten.StartsWith('#')
            || izchisten.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Страница от магазина или място в същата страница. „//“ и „/\“ са чужд
    /// сайт: браузърът ги чете като „https://“.
    /// </summary>
    private static bool EVatreshen(string adres)
    {
        var izchisten = Izchisten(adres);

        return izchisten.StartsWith('#')
            || (izchisten.StartsWith('/')
                && !izchisten.StartsWith("//", StringComparison.Ordinal)
                && !izchisten.StartsWith("/\\", StringComparison.Ordinal));
    }

    /// <summary>
    /// По-тесен от този на връзката: `mailto:` и `#` не са снимки, а `data:` би
    /// внесъл в описанието файл, който не е минал през библиотеката.
    /// </summary>
    private static bool BezopasenAdresNaSnimka(string adres) => OtMrezhataIliPat(Izchisten(adres));

    private static bool OtMrezhataIliPat(string izchisten) =>
        izchisten.StartsWith('/')
        || izchisten.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || izchisten.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    private static string Izchisten(string adres) =>
        new(WebUtility.HtmlDecode(adres ?? string.Empty)
            .Where(znak => !char.IsWhiteSpace(znak) && !char.IsControl(znak))
            .ToArray());
}
