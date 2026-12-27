using System.Net;
using System.Text;

namespace Pero.Domain.Common;

/// <summary>
/// Изчиства описанието на продукта до ограничен набор от етикети (решение Р46).
/// Описанието на файл минава през същия разбор, но с по-широк списък (Р190).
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
/// </summary>
public static class HtmlSanitizer
{
    /// <summary>
    /// Разрешените етикети. Ф1.2 иска „удебеляване, списъци, връзки“;
    /// проучването иска подзаглавия в описанието — затова `h3` и `h4`, но не
    /// `h1` и `h2`: те принадлежат на страницата, не на текста в нея.
    /// </summary>
    private static readonly HashSet<string> Razresheni = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "br", "strong", "em", "ul", "ol", "li", "a", "h3", "h4",
    };

    /// <summary>
    /// Описанието на файл в библиотеката: горните и още пет, колкото бутони има
    /// над полето му. Списъкът на продукта не се разширява с тях, защото неговото
    /// описание стои на страницата в магазина.
    /// </summary>
    private static readonly HashSet<string> RazresheniZaFayl =
        new(Razresheni, StringComparer.OrdinalIgnoreCase)
        {
            "blockquote", "del", "ins", "code", Snimka,
        };

    private const string Snimka = "img";

    /// <summary>Етикети без затварящ. Стекът не ги помни.</summary>
    private static readonly HashSet<string> Prazni = new(StringComparer.OrdinalIgnoreCase)
    {
        "br",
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

    /// <summary>Описанието на продукта (Р46).</summary>
    public static string Clean(string? vhod) => Clean(vhod, Razresheni);

    /// <summary>Описанието на файл в библиотеката (Р190).</summary>
    public static string CleanFileDescription(string? vhod) => Clean(vhod, RazresheniZaFayl);

    private static string Clean(string? vhod, HashSet<string> razresheni)
    {
        if (string.IsNullOrWhiteSpace(vhod))
        {
            return string.Empty;
        }

        var izhod = new StringBuilder(vhod.Length);
        var otvoreni = new Stack<string>();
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

            // Коментар, DOCTYPE, CDATA — пада цялото.
            if (nomer + 1 < vhod.Length && vhod[nomer + 1] == '!')
            {
                nomer = SledKomentar(vhod, nomer);

                continue;
            }

            if (nomer + 1 < vhod.Length && vhod[nomer + 1] == '/')
            {
                nomer = ZatvaryashtEtiket(vhod, nomer, izhod, otvoreni, razresheni);

                continue;
            }

            if (nomer + 1 < vhod.Length && char.IsAsciiLetter(vhod[nomer + 1]))
            {
                nomer = OtvaryashtEtiket(vhod, nomer, izhod, otvoreni, razresheni);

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
            izhod.Append("</").Append(otvoreni.Pop()).Append('>');
        }

        return izhod.ToString().Trim();
    }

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
        Stack<string> otvoreni,
        HashSet<string> razresheni)
    {
        var sled = ImeNaEtiket(vhod, nachalo + 2, out var ime);

        if (ime.Length == 0)
        {
            return nachalo + 2;
        }

        var ugalnik = vhod.IndexOf('>', sled);
        var prodalzhava = ugalnik < 0 ? vhod.Length : ugalnik + 1;

        if (!razresheni.Contains(ime) || !otvoreni.Contains(ime, StringComparer.OrdinalIgnoreCase))
        {
            // Затварящ без отварящ. Пада — инак изходът носи етикет, който
            // затваря нещо в страницата наоколо.
            return prodalzhava;
        }

        // Затваря и всичко, останало отворено вътре: `<p><strong>…</p>`.
        while (otvoreni.Count > 0)
        {
            var otgore = otvoreni.Pop();

            izhod.Append("</").Append(otgore).Append('>');

            if (string.Equals(otgore, ime, StringComparison.OrdinalIgnoreCase))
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
        Stack<string> otvoreni,
        HashSet<string> razresheni)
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

        if (string.Equals(ime, Snimka, StringComparison.OrdinalIgnoreCase))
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
            return prodalzhava;
        }

        izhod.Append('<').Append(ime.ToLowerInvariant());

        if (string.Equals(ime, "a", StringComparison.OrdinalIgnoreCase)
            && atributi.TryGetValue("href", out var adres)
            && BezopasenAdres(adres))
        {
            izhod.Append(" href=\"")
                .Append(WebUtility.HtmlEncode(WebUtility.HtmlDecode(adres)))
                .Append('"');

            // Връзка от описание води навън. `noopener` затваря достъпа до
            // прозореца, `nofollow` не предава класиране на чужда страница.
            izhod.Append(" rel=\"nofollow noopener\"");
        }

        izhod.Append('>');
        otvoreni.Push(ime.ToLowerInvariant());

        return prodalzhava;
    }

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
