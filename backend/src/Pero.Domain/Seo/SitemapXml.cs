using System.Globalization;
using System.Text;

namespace Pero.Domain.Seo;

/// <summary>Един адрес в картата на сайта.</summary>
public sealed record SitemapEntry(string Path, DateTimeOffset? LastModified);

/// <summary>
/// Частите на картата. Една карта на цял магазин би била един файл, който се
/// пресмята наново при всяко поискване; разделена по вид, всяка част се пази
/// поотделно и търсачката вижда от индекса кое се е променило.
///
/// Имената са транслитерирани, за да съвпадат с адресите на витрината
/// (`/kategoriya/`, `/marka/`), а не наполовина на английски.
/// </summary>
public static class SitemapSections
{
    public const string Pages = "stranici";

    public const string Categories = "kategorii";

    public const string Products = "produkti";

    public const string Brands = "marki";

    public const string Series = "serii";

    public const string Tags = "etiketi";

    /// <summary>
    /// Редът е този, по който частите влизат в индекса: първо страниците,
    /// после каталогът отгоре надолу. Статиите идват в Етап 15.
    /// </summary>
    public static readonly string[] All = [Pages, Categories, Products, Brands, Series, Tags];

    public static string Pat(string chast) => $"/sitemap-{chast}.xml";

    public static bool Poznata(string chast) =>
        All.Contains(chast, StringComparer.Ordinal);
}

/// <summary>
/// Самият XML. Чиста функция върху списък адреси: така се проверява с
/// единични тестове, без база и без HTTP, а услугата отгоре се грижи само
/// откъде идват редовете.
/// </summary>
public static class SitemapXml
{
    /// <summary>
    /// Протоколът позволява 50 000 адреса и 50 MB на файл. Магазин, който
    /// надрасне това в един вид, иска номерирани части (`-1`, `-2`); дотогава
    /// таванът пази файла да не стане неограничен, вместо да се окаже
    /// отхвърлен от търсачката, без да сме забелязали.
    /// </summary>
    public const int TavanNaChast = 50_000;

    public static string Urlset(string proizhod, IEnumerable<SitemapEntry> redove)
    {
        var text = new StringBuilder();

        text.AppendLine("""<?xml version="1.0" encoding="UTF-8"?>""");
        text.AppendLine("""<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">""");

        foreach (var red in redove)
        {
            text.AppendLine("  <url>");
            text.AppendLine($"    <loc>{Znatsi(Adres(proizhod, red.Path))}</loc>");

            if (red.LastModified is { } moment)
            {
                text.AppendLine($"    <lastmod>{Vreme(moment)}</lastmod>");
            }

            text.AppendLine("  </url>");
        }

        text.Append("</urlset>");

        return text.ToString();
    }

    public static string Index(string proizhod, IEnumerable<SitemapEntry> chasti)
    {
        var text = new StringBuilder();

        text.AppendLine("""<?xml version="1.0" encoding="UTF-8"?>""");
        text.AppendLine("""<sitemapindex xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">""");

        foreach (var chast in chasti)
        {
            text.AppendLine("  <sitemap>");
            text.AppendLine($"    <loc>{Znatsi(Adres(proizhod, chast.Path))}</loc>");

            if (chast.LastModified is { } moment)
            {
                text.AppendLine($"    <lastmod>{Vreme(moment)}</lastmod>");
            }

            text.AppendLine("  </sitemap>");
        }

        text.Append("</sitemapindex>");

        return text.ToString();
    }

    /// <summary>
    /// Пълният адрес. Отрезъците се кодират поотделно: наклонените черти са
    /// разделители на пътя и не бива да станат `%2F`.
    /// </summary>
    public static string Adres(string proizhod, string pat)
    {
        var otrezatsi = pat.Split('/').Select(Uri.EscapeDataString);

        return proizhod.TrimEnd('/') + string.Join('/', otrezatsi);
    }

    /// <summary>
    /// W3C датата, която протоколът иска. Винаги с инвариантната култура:
    /// решението е `InvariantGlobalization=false`, тъй че иначе машина с
    /// българска подредба би написала датата по друг начин.
    /// </summary>
    private static string Vreme(DateTimeOffset moment) =>
        moment.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);

    private static string Znatsi(string stoynost) => stoynost
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal)
        .Replace("'", "&apos;", StringComparison.Ordinal);
}
