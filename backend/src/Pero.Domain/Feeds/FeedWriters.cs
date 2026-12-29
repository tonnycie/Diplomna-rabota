using System.Globalization;
using System.Text;
using Pero.Domain.Reports;

namespace Pero.Domain.Feeds;

/// <summary>
/// XML фидът: RSS 2.0 с Google пространството `g:` — форматът, който Google,
/// Meta и TikTok четат (`06-drugi-formati.md`). Елементите извън списъка на
/// избраните незадължителни полета просто не се пишат: празен елемент за
/// Google е грешка, не празнота.
/// </summary>
public static class FeedXmlWriter
{
    public const string ContentType = "application/xml; charset=utf-8";

    public const string Razshirenie = "xml";

    public static string Sglobi(
        string zaglavie,
        string adresNaMagazina,
        FeedDialect dialekt,
        IEnumerable<FeedItem> redove,
        IReadOnlySet<string> polja)
    {
        var xml = new StringBuilder();

        xml.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        xml.Append("<rss version=\"2.0\" xmlns:g=\"http://base.google.com/ns/1.0\">\n");
        xml.Append("<channel>\n");

        Element(xml, "title", zaglavie);
        Element(xml, "link", adresNaMagazina);
        Element(xml, "description", zaglavie);

        foreach (var red in redove)
        {
            xml.Append("<item>\n");

            G(xml, dialekt.IdPole, red.Id);
            G(xml, "title", red.Title);
            G(xml, "description", red.Description);
            G(xml, "link", red.Link);

            if (red.ImageLink is not null)
            {
                G(xml, "image_link", red.ImageLink);
            }

            if (polja.Contains("additional_image_link"))
            {
                foreach (var dopalnitelna in red.AdditionalImageLinks)
                {
                    G(xml, "additional_image_link", dopalnitelna);
                }
            }

            G(xml, "price", Pari(red.Price));

            if (polja.Contains("sale_price") && red.SalePrice is { } promo)
            {
                G(xml, "sale_price", Pari(promo));

                if (red.SalePriceEffectiveDate is not null)
                {
                    G(xml, "sale_price_effective_date", red.SalePriceEffectiveDate);
                }
            }

            G(xml, "availability", dialekt.Availability(red.InStock));

            // Винаги „ново“: магазинът продава нови стоки (`02-google-merchant.md`).
            G(xml, "condition", "new");

            if (polja.Contains("brand") && red.Brand is not null)
            {
                G(xml, "brand", red.Brand);
            }

            if (polja.Contains("gtin") && red.Gtin is not null)
            {
                G(xml, "gtin", red.Gtin);
            }

            if (polja.Contains("mpn") && red.Mpn is not null)
            {
                G(xml, "mpn", red.Mpn);
            }

            // Без нито един идентификатор Google иска изричното признание.
            if (red.Brand is null && red.Gtin is null && red.Mpn is null)
            {
                G(xml, "identifier_exists", "no");
            }

            if (red.ItemGroupId is not null)
            {
                G(xml, "item_group_id", red.ItemGroupId);
            }

            if (polja.Contains("product_type") && red.ProductType is not null)
            {
                G(xml, "product_type", red.ProductType);
            }

            if (red.GoogleProductCategory is not null)
            {
                G(xml, "google_product_category", red.GoogleProductCategory);
            }

            if (polja.Contains("shipping_weight") && red.ShippingWeightKg is { } teglo)
            {
                G(xml, "shipping_weight", Teglo(teglo));
            }

            xml.Append("</item>\n");
        }

        xml.Append("</channel>\n");
        xml.Append("</rss>\n");

        return xml.ToString();
    }

    /// <summary>„44.57 EUR“ — стойност + ISO код (цените са в евро, Р48).</summary>
    public static string Pari(decimal suma) =>
        suma.ToString("0.00", CultureInfo.InvariantCulture) + " EUR";

    public static string Teglo(decimal kilogrami) =>
        kilogrami.ToString("0.###", CultureInfo.InvariantCulture) + " kg";

    private static void G(StringBuilder xml, string ime, string stoynost) =>
        xml.Append("<g:").Append(ime).Append('>')
            .Append(Ekraniran(stoynost))
            .Append("</g:").Append(ime).Append(">\n");

    private static void Element(StringBuilder xml, string ime, string stoynost) =>
        xml.Append('<').Append(ime).Append('>')
            .Append(Ekraniran(stoynost))
            .Append("</").Append(ime).Append(">\n");

    /// <summary>XML екраниране + чистене на знаците, които XML 1.0 не носи.</summary>
    internal static string Ekraniran(string tekst)
    {
        var chist = new StringBuilder(tekst.Length);

        foreach (var znak in tekst)
        {
            switch (znak)
            {
                case '&':
                    chist.Append("&amp;");
                    break;
                case '<':
                    chist.Append("&lt;");
                    break;
                case '>':
                    chist.Append("&gt;");
                    break;
                case '\t' or '\n' or '\r':
                    chist.Append(znak);
                    break;
                default:
                    if (znak >= ' ')
                    {
                        chist.Append(znak);
                    }

                    break;
            }
        }

        return chist.ToString();
    }
}

/// <summary>
/// TSV фидът — предпочитаният файлов формат на Google. Същите полета, същият
/// диалект; заглавията са имената на атрибутите, екранирането е на
/// <see cref="CsvDialect.Tsv"/>.
/// </summary>
public static class FeedTsvWriter
{
    public const string ContentType = CsvDialectContentType;

    private const string CsvDialectContentType = "text/tab-separated-values; charset=utf-8";

    public const string Razshirenie = "tsv";

    public static string Sglobi(
        FeedDialect dialekt,
        IEnumerable<FeedItem> redove,
        IReadOnlySet<string> polja)
    {
        var zaglavki = new List<string>
        {
            dialekt.IdPole, "title", "description", "link", "image_link",
        };

        if (polja.Contains("additional_image_link"))
        {
            zaglavki.Add("additional_image_link");
        }

        zaglavki.Add("price");

        if (polja.Contains("sale_price"))
        {
            zaglavki.Add("sale_price");
            zaglavki.Add("sale_price_effective_date");
        }

        zaglavki.Add("availability");
        zaglavki.Add("condition");

        if (polja.Contains("brand"))
        {
            zaglavki.Add("brand");
        }

        if (polja.Contains("gtin"))
        {
            zaglavki.Add("gtin");
        }

        if (polja.Contains("mpn"))
        {
            zaglavki.Add("mpn");
        }

        zaglavki.Add("identifier_exists");
        zaglavki.Add("item_group_id");

        if (polja.Contains("product_type"))
        {
            zaglavki.Add("product_type");
        }

        zaglavki.Add("google_product_category");

        if (polja.Contains("shipping_weight"))
        {
            zaglavki.Add("shipping_weight");
        }

        var tablica = redove.Select(red =>
        {
            var kletki = new List<string>
            {
                red.Id, red.Title, red.Description, red.Link, red.ImageLink ?? string.Empty,
            };

            if (polja.Contains("additional_image_link"))
            {
                // Няколко адреса в TSV се делят със запетая — както при CSV
                // подаване към платформите.
                kletki.Add(string.Join(",", red.AdditionalImageLinks));
            }

            kletki.Add(FeedXmlWriter.Pari(red.Price));

            if (polja.Contains("sale_price"))
            {
                kletki.Add(red.SalePrice is { } promo ? FeedXmlWriter.Pari(promo) : string.Empty);
                kletki.Add(red.SalePriceEffectiveDate ?? string.Empty);
            }

            kletki.Add(dialekt.Availability(red.InStock));
            kletki.Add("new");

            if (polja.Contains("brand"))
            {
                kletki.Add(red.Brand ?? string.Empty);
            }

            if (polja.Contains("gtin"))
            {
                kletki.Add(red.Gtin ?? string.Empty);
            }

            if (polja.Contains("mpn"))
            {
                kletki.Add(red.Mpn ?? string.Empty);
            }

            kletki.Add(red.Brand is null && red.Gtin is null && red.Mpn is null
                ? "no"
                : string.Empty);
            kletki.Add(red.ItemGroupId ?? string.Empty);

            if (polja.Contains("product_type"))
            {
                kletki.Add(red.ProductType ?? string.Empty);
            }

            kletki.Add(red.GoogleProductCategory ?? string.Empty);

            if (polja.Contains("shipping_weight"))
            {
                kletki.Add(red.ShippingWeightKg is { } teglo
                    ? FeedXmlWriter.Teglo(teglo)
                    : string.Empty);
            }

            return (IReadOnlyList<string>)kletki;
        });

        return CsvDialect.Tsv.Sglobi(zaglavki, tablica);
    }
}

/// <summary>Незадължителните полета, които настройката на фида включва/изключва.</summary>
public static class FeedPolja
{
    public static readonly string[] Vsichki =
    [
        "sale_price", "brand", "gtin", "mpn", "product_type",
        "additional_image_link", "shipping_weight",
    ];

    /// <summary>По подразбиране влизат всички — повече данни значи по-добри обяви.</summary>
    public static IReadOnlySet<string> PoPodrazbirane { get; } =
        Vsichki.ToHashSet(StringComparer.Ordinal);
}
