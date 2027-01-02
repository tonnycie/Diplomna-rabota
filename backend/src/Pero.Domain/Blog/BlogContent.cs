using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Pero.Domain.Common;

namespace Pero.Domain.Blog;

/// <summary>
/// Картичката на продукт в статията (решение 7). Малък собствен запис, защото
/// Domain не вижда `CatalogCard` от Application: услугата го попълва от
/// каталожните карти с една заявка за цялата статия.
/// </summary>
public sealed record BlogProductCard(
    Guid Id,
    string Name,
    string Url,
    Guid? ImageMediaAssetId,
    string? ImageAlt,
    decimal? MinPrice,
    decimal? MinPriceBgn,
    bool IsPriceRange,
    bool InStock);

/// <summary>Ред от „Съдържание на статията“: котвата, текстът и нивото (2 или 3).</summary>
public sealed record BlogHeading(string Id, string Text, int Level);

/// <summary>Готовият HTML за магазина и съдържанието му.</summary>
public sealed record BlogContentResult(string Html, IReadOnlyList<BlogHeading> Contents);

/// <summary>
/// Статията, каквато я вижда магазинът (1.4). Входът е минал през
/// <see cref="HtmlSanitizer.CleanBlog"/>: формите на блоковете са точно тези от
/// договора, затова се разпознават като низове, без втори разбор.
///
/// Сървърната страница и React получават ЕДИН И СЪЩ изход — двете рендирания
/// не могат да покажат различна цена или различно съдържание.
/// </summary>
public static partial class BlogContent
{
    private static readonly CultureInfo Bg = CultureInfo.GetCultureInfo("bg-BG");

    /// <summary>Обвивката на таблицата в магазина: област с име, до която се стига с Tab.</summary>
    private const string ObvivkaNaTablitsa =
        "<div class=\"tablitsa-obvivka\" role=\"region\" aria-label=\"Таблица\" tabindex=\"0\">";

    /// <summary>Ид-тата от блоковете „Продукт“, в реда си, всяко веднъж.</summary>
    public static IReadOnlyList<Guid> Produkti(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return [];
        }

        var idta = new List<Guid>();

        foreach (Match blok in ProduktBlok().Matches(html))
        {
            if (Guid.TryParse(blok.Groups["id"].Value, out var id) && !idta.Contains(id))
            {
                idta.Add(id);
            }
        }

        return idta;
    }

    /// <summary>
    /// HTML-ът за страницата: без „Прочети повече“ (на статията се вижда
    /// всичко), с картичките на продуктите (непубликуваният изчезва), с връзка
    /// към видеото, която работи и без JavaScript, и с котви на заглавията.
    /// </summary>
    public static BlogContentResult ZaMagazina(
        string? html,
        IReadOnlyDictionary<Guid, BlogProductCard> karti)
    {
        if (string.IsNullOrEmpty(html))
        {
            return new BlogContentResult(string.Empty, []);
        }

        var tekst = html.Replace(HtmlSanitizer.ReadMoreMarker, string.Empty, StringComparison.Ordinal);

        tekst = ProduktBlok().Replace(tekst, blok =>
            Guid.TryParse(blok.Groups["id"].Value, out var id) && karti.TryGetValue(id, out var karta)
                ? Kartichka(karta)
                : string.Empty);

        tekst = VideoBlok().Replace(tekst, blok =>
        {
            var video = BlogVideo.Razberi(WebUtility.HtmlDecode(blok.Groups["video"].Value));

            if (video is not { } namereno)
            {
                return blok.Value;
            }

            var sayt = namereno.Sayt == BlogVideo.YouTube ? "в YouTube" : "във Vimeo";

            return blok.Value
                + "<a class=\"video__pusni\" href=\""
                + WebUtility.HtmlEncode(BlogVideo.NaSayta(namereno.Sayt, namereno.Id))
                + "\" target=\"_blank\" rel=\"nofollow noopener\">Пусни видеото "
                + WebUtility.HtmlEncode(sayt)
                + "</a>";
        });

        // Таблицата (5.3) се плъзга настрани в своя обвивка, а страницата не става
        // по-широка. В базата обвивка няма. Чистенето пише отварящия етикет винаги
        // в този вид и затваря всеки отворен — двойките са цели, и вложени.
        tekst = tekst
            .Replace("<table class=\"tablitsa\">", ObvivkaNaTablitsa + "<table class=\"tablitsa\">", StringComparison.Ordinal)
            .Replace("</table>", "</table></div>", StringComparison.Ordinal);

        var sadarzhanie = new List<BlogHeading>();
        var zaeti = new HashSet<string>(StringComparer.Ordinal);

        tekst = Zaglavie().Replace(tekst, zaglavie =>
        {
            var nivo = zaglavie.Groups["nivo"].Value[0] - '0';
            var nadpis = HtmlText.Plain(zaglavie.Groups["telo"].Value);
            var osnova = Slug.Create(nadpis);
            var id = Svoboden("r-" + (osnova.Length == 0 ? "zaglavie" : osnova), zaeti);

            sadarzhanie.Add(new BlogHeading(id, nadpis, nivo));

            return $"<h{nivo} id=\"{WebUtility.HtmlEncode(id)}\"{zaglavie.Groups["atributi"].Value}>"
                + zaglavie.Groups["telo"].Value
                + $"</h{nivo}>";
        });

        return new BlogContentResult(tekst, sadarzhanie);
    }

    /// <summary>`-2`, `-3`… при повторено заглавие: котвата трябва да води на едно място.</summary>
    private static string Svoboden(string osnova, HashSet<string> zaeti)
    {
        var id = osnova;

        for (var nomer = 2; !zaeti.Add(id); nomer++)
        {
            id = $"{osnova}-{nomer.ToString(CultureInfo.InvariantCulture)}";
        }

        return id;
    }

    /// <summary>
    /// Картичката: снимка, име и цена, със същия текст на цената и „Изчерпан“
    /// като в картите под продукта (`_ProduktoviKarti.cshtml`). Културата е
    /// изрично българска: тази функция не знае в каква заявка се вика.
    /// </summary>
    private static string Kartichka(BlogProductCard karta)
    {
        var izhod = new StringBuilder();

        izhod.Append("<div class=\"produkt-blok\"><a class=\"produkt-blok__karta\" href=\"")
            .Append(WebUtility.HtmlEncode(karta.Url))
            .Append("\">");

        if (karta.ImageMediaAssetId is { } snimka)
        {
            izhod.Append("<img src=\"/media/")
                .Append(snimka.ToString("D"))
                .Append("/card\" alt=\"")
                .Append(WebUtility.HtmlEncode(karta.ImageAlt ?? karta.Name))
                .Append("\" loading=\"lazy\" width=\"400\" height=\"400\" />");
        }

        izhod.Append("<span class=\"produkt-blok__ime\">")
            .Append(WebUtility.HtmlEncode(karta.Name))
            .Append("</span>");

        if (karta.MinPrice is { } cena)
        {
            var tekst = (karta.IsPriceRange ? "от " : string.Empty)
                + cena.ToString("N2", Bg) + " €"
                + (karta.MinPriceBgn is { } leva ? $" ({leva.ToString("N2", Bg)} лв.)" : string.Empty);

            izhod.Append("<span class=\"produkt-blok__cena\">")
                .Append(WebUtility.HtmlEncode(tekst))
                .Append("</span>");
        }

        if (!karta.InStock)
        {
            izhod.Append("<span class=\"produkt-blok__izcherpan\">Изчерпан</span>");
        }

        return izhod.Append("</a></div>").ToString();
    }

    [GeneratedRegex("<div class=\"produkt-blok\" data-produkt=\"(?<id>[0-9a-f-]{36})\"></div>", RegexOptions.CultureInvariant)]
    private static partial Regex ProduktBlok();

    [GeneratedRegex("<figure class=\"video\" data-video=\"(?<video>[^\"]*)\">", RegexOptions.CultureInvariant)]
    private static partial Regex VideoBlok();

    /// <summary>
    /// Заглавие 2 и 3 с атрибутите си (само `style` след чистенето) и тялото.
    /// Вложено заглавие в заглавие няма: разборът затваря първото.
    /// </summary>
    [GeneratedRegex("<h(?<nivo>[23])(?<atributi>(?: style=\"[^\"]*\")?)>(?<telo>.*?)</h\\k<nivo>>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex Zaglavie();
}
