using System.Net;
using System.Text;

namespace Pero.Domain.Common;

/// <summary>
/// Видимият текст на HTML, който вече е минал през <see cref="HtmlSanitizer"/>.
/// На сурово не бива да се вика: тук `script` е етикет като всеки друг и
/// съдържанието му би излязло като текст.
/// </summary>
public static class HtmlText
{
    /// <summary>
    /// Етикети, които не прекъсват думата: „ед&lt;strong&gt;но&lt;/strong&gt;“ е
    /// една дума. Всички останали са край на ред или на блок.
    /// </summary>
    private static readonly HashSet<string> VatreVReda =
        ["strong", "em", "del", "ins", "code", "a", "span"];

    /// <summary>
    /// Текстът с декодирани знаци и по един интервал между блоковете, без
    /// интервали в краищата. Без видим текст е празен низ.
    /// </summary>
    public static string Plain(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var tekst = new StringBuilder(html.Length);
        var nomer = 0;

        while (nomer < html.Length)
        {
            var etiket = html.IndexOf('<', nomer);

            if (etiket < 0)
            {
                etiket = html.Length;
            }

            tekst.Append(WebUtility.HtmlDecode(html[nomer..etiket]));

            if (etiket == html.Length)
            {
                break;
            }

            var kray = html.IndexOf('>', etiket);

            if (kray < 0)
            {
                break;
            }

            if (!VatreVReda.Contains(Ime(html.AsSpan(etiket + 1, kray - etiket - 1))))
            {
                tekst.Append(' ');
            }

            nomer = kray + 1;
        }

        // Без аргумент `Split` реже по всеки бял знак, и по твърдия интервал.
        return string.Join(
            ' ', tekst.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>„strong“ и от `&lt;strong&gt;`, и от `&lt;/strong&gt;`.</summary>
    private static string Ime(ReadOnlySpan<char> etiket)
    {
        etiket = etiket.TrimStart('/');

        var dalzhina = 0;

        while (dalzhina < etiket.Length && char.IsAsciiLetterOrDigit(etiket[dalzhina]))
        {
            dalzhina++;
        }

        return etiket[..dalzhina].ToString();
    }
}
