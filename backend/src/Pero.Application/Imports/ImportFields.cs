using System.Text.RegularExpressions;
using Pero.Domain.Exports;
using Pero.Domain.Imports;

namespace Pero.Application.Imports;

/// <summary>
/// Целевите полета на импорта и речниците, по които качен файл се разпознава
/// и съпоставя (`08-mapvane-kam-bazata.md`). Ключовете са СЪЩИТЕ като в
/// регистъра на експорта — една номенклатура за двете посоки; импортът добавя
/// само своите: двойките атрибутни колони и двете Magento особености.
/// </summary>
public static partial class ImportFields
{
    public const string AttributeName = "attribute_name";
    public const string AttributeValue = "attribute_value";
    public const string MagentoAttributes = "magento_attributes";
    public const string MagentoVariations = "magento_variations";

    /// <summary>„Публикувано“ на WooCommerce: на вариация значи включен/изключен.</summary>
    public const string WcPublished = "wc_published";

    /// <summary>
    /// Всички целеви полета за дропдауна „наше поле“. Етикетите са имената от
    /// нашия формат — човекът ги знае от експорта.
    /// </summary>
    public static readonly IReadOnlyList<ImportField> All = Postroi();

    private static IReadOnlyList<ImportField> Postroi()
    {
        var poleta = new List<ImportField>();

        foreach (var kolona in ExportColumns.All)
        {
            // Чадърът „Атрибути“ при импорт е двойките колони долу; статусът,
            // видимостта и „публикуван на“ не се импортират — импортът никога
            // не публикува (решение 5).
            if (kolona.Dinamichna
                || kolona.Klyuch is "status" or "wc_visibility" or "published_at")
            {
                continue;
            }

            poleta.Add(new ImportField(kolona.Klyuch, kolona.ImeNash));
        }

        poleta.Add(new ImportField(AttributeName, "Атрибут – име"));
        poleta.Add(new ImportField(AttributeValue, "Атрибут – стойност(и)"));
        poleta.Add(new ImportField(MagentoAttributes, "Magento: атрибути (key=value)"));
        poleta.Add(new ImportField(MagentoVariations, "Magento: вариации"));

        return poleta;
    }

    private static readonly HashSet<string> Klyuchove =
        All.Select(pole => pole.Key).ToHashSet(StringComparer.Ordinal);

    public static bool Poznat(string klyuch) => Klyuchove.Contains(klyuch);

    // --- Речниците по източник ---------------------------------------------

    /// <summary>Нашият формат: имената по подразбиране от регистъра на експорта.</summary>
    private static readonly Dictionary<string, string> NashZaglavki = ExportColumns.All
        .Where(kolona => !kolona.Dinamichna)
        .Where(kolona => kolona.Klyuch is not ("status" or "wc_visibility" or "published_at"))
        .ToDictionary(kolona => kolona.ImeNash, kolona => kolona.Klyuch, StringComparer.Ordinal);

    /// <summary>
    /// WooCommerce: точните колони от реалния експорт. Каквото го няма тук
    /// (данъци, доставка, отзиви, `Мета: *`), се предлага като „Не импортирай“ —
    /// данъчните се игнорират (решение 19), чуждото SEO не се внася (решение 10).
    /// </summary>
    private static readonly Dictionary<string, string> WcZaglavki = new(StringComparer.Ordinal)
    {
        ["ID"] = "product_number",
        ["Вид"] = "row_kind",
        ["Код"] = "sku",
        ["GTIN, UPC, EAN, or ISBN"] = "gtin",
        ["Име"] = "name",
        ["Публикувано"] = WcPublished,
        ["Кратко описание"] = "short_description",
        ["Описание"] = "description",
        ["Начална дата на намалението"] = "sale_from",
        ["Крайна дата на намалението"] = "sale_to",
        ["В наличност?"] = "in_stock",
        ["Наличност"] = "stock",
        ["Ниска наличност"] = "low_stock",
        ["Тегло (кг)"] = "wc_weight_kg",
        ["Дължина (см)"] = "length_cm",
        ["Ширина (см)"] = "width_cm",
        ["Височина (см)"] = "height_cm",
        ["Промоционална цена:"] = "sale_price",
        ["Редовна цена:"] = "price",
        ["Категории"] = "categories",
        ["Етикети"] = "tags",
        ["Марки"] = "brands",
        ["Изображения"] = "images",
        ["Родителски"] = "parent",
        ["По-скъпи"] = "upsells",
        ["Кръстосани продажби"] = "cross_sells",
        ["Позиция"] = "sort_order",
    };

    /// <summary>
    /// Magento 2 (`05-magento.md`). SEO колоните нарочно липсват (решение 10);
    /// служебните (attribute_set_code, store_view_code…) остават несъпоставени
    /// и се подминават с предупреждение в прегледа.
    /// </summary>
    private static readonly Dictionary<string, string> MagentoZaglavki = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sku"] = "sku",
        ["name"] = "name",
        ["description"] = "description",
        ["short_description"] = "short_description",
        ["product_type"] = "row_kind",
        ["categories"] = "categories",
        ["price"] = "price",
        ["special_price"] = "sale_price",
        ["special_price_from_date"] = "sale_from",
        ["special_price_to_date"] = "sale_to",
        ["qty"] = "stock",
        ["is_in_stock"] = "in_stock",
        ["manage_stock"] = "track_stock",
        ["base_image"] = "images",
        ["additional_images"] = "images",
        ["additional_attributes"] = MagentoAttributes,
        ["configurable_variations"] = MagentoVariations,
        ["url_key"] = "slug",
        ["weight"] = "wc_weight_kg",
    };

    [GeneratedRegex("^Име на атрибута \\d+$")]
    private static partial Regex WcImeNaAtribut();

    [GeneratedRegex("^Стойност\\(и\\) на атрибута \\d+$")]
    private static partial Regex WcStoynostNaAtribut();

    // --- Разпознаване ---------------------------------------------------------

    /// <summary>
    /// Кой е файлът, по заглавния ред: брои се кой речник познава най-много
    /// колони. „Системно ID“ и „№“ издават нашия формат; „Редовна цена:“ и
    /// `Мета: *` — WooCommerce; `sku`+`product_type` — Magento.
    /// </summary>
    public static ImportSource Detect(IReadOnlyList<string> headers)
    {
        var nash = headers.Count(zaglavka => NashZaglavki.ContainsKey(zaglavka));
        var wc = headers.Count(zaglavka => WcZaglavki.ContainsKey(zaglavka)
            || zaglavka.StartsWith("Мета: ", StringComparison.Ordinal));
        var magento = headers.Count(zaglavka => MagentoZaglavki.ContainsKey(zaglavka));

        // „Системно ID“ и „№“ са само наши; при близък резултат те решават —
        // иначе нашият формат и WC си приличат нарочно (едни и същи имена).
        if (headers.Contains("Системно ID") || headers.Contains("№"))
        {
            nash += 10;
        }

        if (magento >= nash && magento >= wc)
        {
            return ImportSource.Magento;
        }

        return nash > wc ? ImportSource.Nash : ImportSource.WooCommerce;
    }

    /// <summary>Предложеното поле за една колона от файла, или null за „Не импортирай“.</summary>
    public static string? Suggest(ImportSource source, string header)
    {
        switch (source)
        {
            case ImportSource.Magento:
                return MagentoZaglavki.GetValueOrDefault(header);

            case ImportSource.Nash:
                if (NashZaglavki.TryGetValue(header, out var nash))
                {
                    return nash;
                }

                break;

            default:
                if (WcZaglavki.TryGetValue(header, out var wc))
                {
                    return wc;
                }

                break;
        }

        // Атрибутните четворки са общи за нашия формат и WooCommerce;
        // „видим“ и „глобален“ не носят нищо за нас.
        if (WcImeNaAtribut().IsMatch(header))
        {
            return AttributeName;
        }

        if (WcStoynostNaAtribut().IsMatch(header))
        {
            return AttributeValue;
        }

        return null;
    }
}
