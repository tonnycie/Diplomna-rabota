using System.Text;
using System.Text.RegularExpressions;

namespace Pero.Domain.Seo;

/// <summary>
/// Шаблоните за мета заглавие и мета описание (решение Р51, Р57).
///
/// Двеста продукта не получават мета заглавия на ръка, а празно поле не бива
/// да значи празно заглавие. Затова шаблонът живее в настройките, а тук са
/// чистите функции, които го проверяват и попълват — без база, без заявка,
/// проверими с единични тестове.
///
/// Най-важното поведение е **свиването на разделителите**. Шаблон
/// „{{name}} — {{brand}} | {{site}}“ при продукт без марка не бива да дава
/// „Име —  | Перо“. Наивната замяна прави точно това и дефектът се вижда едва
/// в резултатите на търсачката, където вече е късно.
/// </summary>
public static partial class SeoTemplate
{
    /// <summary>Разделителите, които се свиват. Редът няма значение.</summary>
    private static readonly string[] Razdeliteli = ["—", "|", "·", "–"];

    /// <summary>
    /// Позволените променливи по вид страница. Непозната променлива се отказва
    /// при ЗАПИС (виж <see cref="Nepoznati"/>): шаблон, който тихо слага
    /// „{{brnd}}“ в заглавието на двеста продукта, е по-лош от отказ.
    /// </summary>
    public static IReadOnlyList<string> Promenlivi(SeoPageKind kind) => kind switch
    {
        SeoPageKind.Home => ["site", "tagline"],
        SeoPageKind.Category => ["name", "parent", "site"],
        SeoPageKind.Product => ["name", "brand", "series", "category", "price", "site"],
        SeoPageKind.Brand => ["name", "site"],
        SeoPageKind.Series => ["name", "brand", "site"],
        SeoPageKind.Tag => ["name", "kind", "site"],
        SeoPageKind.Article => ["name", "site"],
        _ => ["site"],
    };

    /// <summary>
    /// Подразбиращите се шаблони. Стоят тук, а не в сеитбата: празна база
    /// трябва да дава смислени заглавия от първия ден, а и екранът показва
    /// точно тези стойности като начални.
    /// </summary>
    public static string ZaglavieNaPodrazbirane(SeoPageKind kind) => kind switch
    {
        SeoPageKind.Home => "{{site}} — {{tagline}}",
        SeoPageKind.Category => "{{name}} | {{site}}",
        SeoPageKind.Product => "{{name}} — {{brand}} | {{site}}",
        SeoPageKind.Brand => "{{name}} | {{site}}",
        SeoPageKind.Series => "{{name}} — {{brand}} | {{site}}",
        SeoPageKind.Tag => "{{name}} | {{site}}",
        SeoPageKind.Article => "{{name}} | {{site}}",
        _ => "{{site}}",
    };

    public static string OpisanieNaPodrazbirane(SeoPageKind kind) => kind switch
    {
        SeoPageKind.Category => "{{name}} от {{site}}. Подбрани модели, доставка в цялата страна.",
        SeoPageKind.Product => "{{name}} от {{brand}}. {{price}} с ДДС, доставка в цялата страна.",
        _ => string.Empty,
    };

    /// <summary>
    /// Променливите в шаблона, които видът не позволява. Празен списък значи,
    /// че шаблонът може да се запише.
    /// </summary>
    public static IReadOnlyList<string> Nepoznati(string? template, SeoPageKind kind)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return [];
        }

        var pozvoleni = Promenlivi(kind);

        return Promenliva()
            .Matches(template)
            .Select(sreshtane => sreshtane.Groups[1].Value.Trim())
            .Where(ime => !pozvoleni.Contains(ime, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Попълва шаблона и СВИВА разделителите около празните стойности.
    ///
    /// Правилото при изпускане на част: остава разделителят на запазената част
    /// преди нея. „A — B | C“ без B дава „A — C“. Детерминирано и обяснимо;
    /// за търсачката двата варианта са еднакви, но за човек, който чете
    /// екрана, непредвидимият изход е дефект.
    /// </summary>
    public static string Popalni(string? template, IReadOnlyDictionary<string, string?> stoynosti)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return string.Empty;
        }

        var chasti = NaChasti(template);
        var zapazeni = new List<(string Tekst, string? Sled)>();

        foreach (var (surovaChast, sled) in chasti)
        {
            var popalnena = Promenliva().Replace(surovaChast, sreshtane =>
            {
                var ime = sreshtane.Groups[1].Value.Trim();

                return stoynosti.TryGetValue(ime, out var stoynost) ? stoynost ?? string.Empty : string.Empty;
            });

            var izchistena = BeliZnaci().Replace(popalnena, " ").Trim();

            if (izchistena.Length > 0)
            {
                zapazeni.Add((izchistena, sled));
            }
        }

        var izhod = new StringBuilder();

        for (var nomer = 0; nomer < zapazeni.Count; nomer++)
        {
            izhod.Append(zapazeni[nomer].Tekst);

            if (nomer < zapazeni.Count - 1 && zapazeni[nomer].Sled is { } razdelitel)
            {
                izhod.Append(' ').Append(razdelitel).Append(' ');
            }
            else if (nomer < zapazeni.Count - 1)
            {
                izhod.Append(' ');
            }
        }

        return izhod.ToString();
    }

    /// <summary>
    /// Разрязва шаблона по разделителите и запомня кой разделител стои след
    /// всяка част. Последната част няма разделител след себе си.
    /// </summary>
    private static List<(string Chast, string? Sled)> NaChasti(string template)
    {
        var chasti = new List<(string, string?)>();
        var nachalo = 0;

        for (var nomer = 0; nomer < template.Length; nomer++)
        {
            var namereni = Razdeliteli.FirstOrDefault(razdelitel =>
                string.CompareOrdinal(template, nomer, razdelitel, 0, razdelitel.Length) == 0);

            if (namereni is null)
            {
                continue;
            }

            chasti.Add((template[nachalo..nomer], namereni));
            nomer += namereni.Length - 1;
            nachalo = nomer + 1;
        }

        chasti.Add((template[nachalo..], null));

        return chasti;
    }

    [GeneratedRegex(@"\{\{\s*([A-Za-z]+)\s*\}\}")]
    private static partial Regex Promenliva();

    [GeneratedRegex(@"\s+")]
    private static partial Regex BeliZnaci();
}
