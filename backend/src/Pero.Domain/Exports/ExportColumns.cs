using Pero.Domain.Catalog;
using Pero.Domain.Common;

namespace Pero.Domain.Exports;

/// <summary>
/// Число в експорта, което НЕ е пари: наличност, тегло в килограми, размери.
/// Отделен тип, защото писачът форматира парите с две десетични, а числата —
/// с толкова, колкото имат (виж CsvDialect.Pari и CsvDialect.Chislo); гол
/// decimal в колоните би направил избора невидим.
/// </summary>
public readonly record struct ExportChislo(decimal Stoynost);

/// <summary>
/// Една изнасяна колона: ключ, български имена по подразбиране и източникът —
/// функцията, която я чете от сглобения ред. Регистърът е по модела на
/// <see cref="Media.MediaVariants"/>: имената се пишат в профилите в базата и
/// се четат от панела, затова стоят в домейна, на едно място.
/// </summary>
public sealed class ExportColumn
{
    /// <summary>Ключът, с който колоната се пази в профила. Не се превежда и не се сменя.</summary>
    public required string Klyuch { get; init; }

    /// <summary>Името по подразбиране в „наш формат“. Потребителят може да го преименува.</summary>
    public required string ImeNash { get; init; }

    /// <summary>
    /// Точното име на колоната в WooCommerce CSV (от реалния експорт в
    /// `01-woocommerce-csv.md`). Null значи, че колоната не влиза в WC шаблона.
    /// </summary>
    public string? ImeWooCommerce { get; init; }

    /// <summary>Дали колоната е само за „наш формат“ (ImeWooCommerce == null).</summary>
    public bool SamoNash => ImeWooCommerce is null;

    /// <summary>Мета/SEO колона — влиза само когато профилът каже „мета: да“.</summary>
    public bool Meta { get; init; }

    /// <summary>
    /// Колона-чадър, която при генериране се разгъва в няколко истински
    /// колони (атрибутите: по четворка на атрибут, като WooCommerce).
    /// Стойността ѝ тук е винаги null.
    /// </summary>
    public bool Dinamichna { get; init; }

    /// <summary>
    /// Източникът: как се чете от сглобения ред (продукт/вариант/галерия/
    /// таксономии). Връща null за „празна клетка“, низ, bool (1/0), int,
    /// decimal (ПАРИ), <see cref="ExportChislo"/> (голо число), DateOnly или
    /// DateTimeOffset — писачът ги форматира по диалекта.
    /// </summary>
    public required Func<ExportRow, object?> Stoynost { get; init; }
}

/// <summary>
/// Регистърът на всички изнасяни полета (мапването поле-по-поле е в
/// `08-mapvane-kam-bazata.md`). Редът тук е редът по подразбиране на „наш
/// формат“; WC шаблонът взима своето подмножество в реда на реалния WC файл.
///
/// Правилото за редовете: полетата на ПРОДУКТА излизат на реда-родител и на
/// простия ред, а на реда-вариация са празни (стойностите им се четат от
/// родителя при импорт); полетата на ВАРИАНТА излизат на простия ред и на
/// вариацията, а на родителя са празни — както прави WooCommerce.
/// </summary>
public static class ExportColumns
{
    /// <summary>Ключът на колоната-чадър за атрибутите.</summary>
    public const string Atributi = "attributes";

    /// <summary>Стойностите на „Вид“ — токените на WooCommerce, общи за двата шаблона.</summary>
    public const string VidProst = "simple";
    public const string VidRoditel = "variable";
    public const string VidVariaciya = "variation";

    /// <summary>
    /// „Родителски“ като `id:N` — формата, който импортерът на WooCommerce
    /// разбира, когато родителят няма SKU. N е стойността от колоната „№“/„ID“
    /// на реда-родител в същия файл.
    /// </summary>
    public static string Roditelski(int productNumber) => $"id:{productNumber}";

    /// <summary>
    /// „Публикувано“ на WooCommerce: 1 публикуван, 0 private, -1 чернова,
    /// 2 чакащ преглед. Нашите състояния без пряк аналог отиват при
    /// най-близкото: скритият и спреният са private (имали са адрес),
    /// насроченият е чернова (още го няма).
    /// </summary>
    public static int WcPublikuvano(ProductStatus status) => status switch
    {
        ProductStatus.Published => 1,
        ProductStatus.PendingReview => 2,
        ProductStatus.Hidden => 0,
        ProductStatus.Discontinued => 0,
        _ => -1,
    };

    public static readonly IReadOnlyList<ExportColumn> All =
    [
        // --- Самоличност --------------------------------------------------
        new()
        {
            Klyuch = "product_number",
            ImeNash = "№",
            ImeWooCommerce = "ID",
            // Номерът е на продукта: вариацията сочи родителя си в „Родителски“.
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : red.Product.Number,
        },
        new()
        {
            Klyuch = "product_id",
            ImeNash = "Системно ID",
            // Guid-ът е за кръговия пренос (мачване „наше ID“ при импорт);
            // WooCommerce няма какво да прави с него.
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : red.Product.Id.ToString(),
        },
        new()
        {
            Klyuch = "variant_id",
            ImeNash = "Системно ID на варианта",
            Stoynost = red => red.Variant?.Id.ToString(),
        },
        new()
        {
            Klyuch = "row_kind",
            ImeNash = "Вид",
            ImeWooCommerce = "Вид",
            Stoynost = red => red.Kind switch
            {
                ExportRowKind.Roditel => VidRoditel,
                ExportRowKind.Variaciya => VidVariaciya,
                _ => VidProst,
            },
        },
        new()
        {
            Klyuch = "sku",
            ImeNash = "Код",
            ImeWooCommerce = "Код",
            Stoynost = red => red.Variant?.Sku,
        },
        new()
        {
            Klyuch = "gtin",
            ImeNash = "GTIN",
            ImeWooCommerce = "GTIN, UPC, EAN, or ISBN",
            Stoynost = red => red.Variant?.Gtin,
        },
        new()
        {
            Klyuch = "mpn",
            ImeNash = "MPN",
            Stoynost = red => red.Variant?.Mpn,
        },
        new()
        {
            Klyuch = "name",
            ImeNash = "Име",
            ImeWooCommerce = "Име",
            // Вариацията носи името с осите си — както WooCommerce пише
            // „Писалка - Черен, EF“ — за да се чете файлът и от човек.
            Stoynost = red => red.Kind == ExportRowKind.Variaciya && red.Axes.Count > 0
                ? red.Product.Name + " - " + string.Join(", ", red.Axes.Select(os => os.ValueName))
                : red.Product.Name,
        },
        new()
        {
            Klyuch = "slug",
            ImeNash = "Адрес",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : red.Product.Slug,
        },
        new()
        {
            Klyuch = "product_kind",
            ImeNash = "Тип продукт",
            // Петте типа (Instrument, Consumable…) — наша класификация, без
            // еквивалент навън.
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : red.Product.Kind.ToString(),
        },

        // --- Състояние ----------------------------------------------------
        new()
        {
            Klyuch = "status",
            ImeNash = "Статус",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : red.Product.Status.ToString(),
        },
        new()
        {
            Klyuch = "wc_published",
            ImeNash = "Публикувано (WC)",
            ImeWooCommerce = "Публикувано",
            // На вариацията: включена/изключена, както WooCommerce пише 1/0
            // за активните/спрените вариации.
            Stoynost = red => red.Kind == ExportRowKind.Variaciya
                ? (red.Variant!.IsActive ? 1 : 0)
                : WcPublikuvano(red.Product.Status),
        },
        new()
        {
            Klyuch = "wc_visibility",
            ImeNash = "Видимост (WC)",
            ImeWooCommerce = "Видимост в каталога",
            // Нямаме скриване от каталог/търсене поотделно — всичко видимо е
            // "visible"; какво изобщо излиза решава статусът.
            Stoynost = _ => "visible",
        },
        new()
        {
            Klyuch = "variant_active",
            ImeNash = "Активен вариант",
            Stoynost = red => red.Variant is null ? null : (red.Variant.IsActive ? 1 : 0),
        },
        new()
        {
            Klyuch = "published_at",
            ImeNash = "Публикуван на",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : red.Product.PublishedAt,
        },
        new()
        {
            Klyuch = "sort_order",
            ImeNash = "Подредба",
            ImeWooCommerce = "Позиция",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya
                ? red.Variant!.SortOrder
                : red.Product.SortOrder,
        },

        // --- Текстове -----------------------------------------------------
        new()
        {
            Klyuch = "short_description",
            ImeNash = "Кратко описание",
            ImeWooCommerce = "Кратко описание",
            // HTML, както е в базата (чистен при запис) — WooCommerce държи
            // HTML в същата колона.
            Stoynost = red => red.Kind == ExportRowKind.Variaciya
                ? null
                : Prazno(red.Product.ShortDescription),
        },
        new()
        {
            Klyuch = "description",
            ImeNash = "Описание",
            ImeWooCommerce = "Описание",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya
                ? null
                : Prazno(red.Product.Description),
        },

        // --- Цена (на варианта, винаги — Р40) ------------------------------
        new()
        {
            Klyuch = "price",
            ImeNash = "Редовна цена",
            ImeWooCommerce = "Редовна цена:",
            // В евро, с ДДС, както е в базата. Левове в експорта няма:
            // втората валута се смята при показване (Р48).
            Stoynost = red => red.Variant?.Price,
        },
        new()
        {
            Klyuch = "sale_price",
            ImeNash = "Промоционална цена",
            ImeWooCommerce = "Промоционална цена:",
            Stoynost = red => red.Variant?.SalePrice,
        },
        new()
        {
            Klyuch = "sale_from",
            ImeNash = "Намаление от",
            ImeWooCommerce = "Начална дата на намалението",
            // Дата по българския ден на магазина: човекът е избрал ден, не
            // момент (Р202), и WooCommerce чака дата.
            Stoynost = red => Den(red.Variant?.SaleStartsAt),
        },
        new()
        {
            Klyuch = "sale_to",
            ImeNash = "Намаление до",
            ImeWooCommerce = "Крайна дата на намалението",
            Stoynost = red => Den(red.Variant?.SaleEndsAt),
        },

        // --- Наличност (логиката на витрината, не суровите колони) ---------
        new()
        {
            Klyuch = "in_stock",
            ImeNash = "В наличност?",
            ImeWooCommerce = "В наличност?",
            Stoynost = red => red.Variant is null ? null : (red.MozheDaSeKupi ? 1 : 0),
        },
        new()
        {
            Klyuch = "stock",
            ImeNash = "Наличност",
            ImeWooCommerce = "Наличност",
            // Числото излиза само при следен вариант: при неследен то е
            // останало отпреди и не значи нищо (Р207).
            Stoynost = red => red.Variant is { TrackStock: true } variant ? variant.Stock : null,
        },
        new()
        {
            Klyuch = "track_stock",
            ImeNash = "Следене на наличност",
            Stoynost = red => red.Variant is null ? null : (red.Variant.TrackStock ? 1 : 0),
        },
        new()
        {
            Klyuch = "stock_status",
            ImeNash = "Складов статус",
            // Значи нещо само при неследен вариант; изнася се винаги, за да
            // се върне същото при импорт.
            Stoynost = red => red.Variant?.StockStatus.ToString(),
        },
        new()
        {
            Klyuch = "expected_on",
            ImeNash = "Очаква се на",
            Stoynost = red => red.Variant?.ExpectedOn,
        },
        new()
        {
            Klyuch = "low_stock",
            ImeNash = "Праг ниска наличност",
            ImeWooCommerce = "Ниска наличност",
            Stoynost = red => red.Variant?.LowStockThreshold,
        },
        new()
        {
            Klyuch = "pack_size",
            ImeNash = "Брой в опаковка",
            Stoynost = red => red.Variant?.PackSize,
        },

        // --- Размери ------------------------------------------------------
        new()
        {
            Klyuch = "weight_grams",
            ImeNash = "Тегло (г)",
            // Нашата мярка е грамове (Р214); килограмите са за WC колоната долу.
            Stoynost = red => red.Variant?.WeightGrams,
        },
        new()
        {
            Klyuch = "wc_weight_kg",
            ImeNash = "Тегло (кг)",
            ImeWooCommerce = "Тегло (кг)",
            Stoynost = red => red.Variant?.WeightGrams is { } gramove
                ? new ExportChislo(gramove / 1000m)
                : null,
        },
        new()
        {
            Klyuch = "length_cm",
            ImeNash = "Дължина (см)",
            ImeWooCommerce = "Дължина (см)",
            Stoynost = red => Chislo(red.Variant?.LengthCm),
        },
        new()
        {
            Klyuch = "width_cm",
            ImeNash = "Ширина (см)",
            ImeWooCommerce = "Ширина (см)",
            Stoynost = red => Chislo(red.Variant?.WidthCm),
        },
        new()
        {
            Klyuch = "height_cm",
            ImeNash = "Височина (см)",
            ImeWooCommerce = "Височина (см)",
            Stoynost = red => Chislo(red.Variant?.HeightCm),
        },

        // --- Таксономии и галерия ------------------------------------------
        new()
        {
            Klyuch = "categories",
            ImeNash = "Категории",
            ImeWooCommerce = "Категории",
            // Път с „ > “, няколко категории със „, “ — кодирането на
            // WooCommerce, прието и за нашия формат.
            Stoynost = red => red.Kind == ExportRowKind.Variaciya
                ? null
                : Spisak(red.CategoryPaths),
        },
        new()
        {
            Klyuch = "tags",
            ImeNash = "Етикети",
            ImeWooCommerce = "Етикети",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : Spisak(red.TagNames),
        },
        new()
        {
            Klyuch = "brands",
            ImeNash = "Марки",
            ImeWooCommerce = "Марки",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : Spisak(red.BrandNames),
        },
        new()
        {
            Klyuch = "series",
            ImeNash = "Серия",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : red.SeriesName,
        },
        new()
        {
            Klyuch = "images",
            ImeNash = "Изображения",
            ImeWooCommerce = "Изображения",
            // Абсолютни адреси, главната първа, със „, “ между тях. На
            // вариацията — снимката на варианта, ако има своя.
            Stoynost = red => Spisak(red.ImageUrls),
        },

        // --- Връзки ---------------------------------------------------------
        new()
        {
            Klyuch = "parent",
            ImeNash = "Родителски",
            ImeWooCommerce = "Родителски",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya
                ? Roditelski(red.Product.Number)
                : null,
        },
        new()
        {
            Klyuch = "upsells",
            ImeNash = "По-скъпи",
            ImeWooCommerce = "По-скъпи",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : Spisak(red.Upsells),
        },
        new()
        {
            Klyuch = "cross_sells",
            ImeNash = "Кръстосани продажби",
            ImeWooCommerce = "Кръстосани продажби",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : Spisak(red.CrossSells),
        },

        // --- Атрибути (чадър: разгъва се при генериране) --------------------
        new()
        {
            Klyuch = Atributi,
            ImeNash = "Атрибути",
            ImeWooCommerce = "Атрибути",
            Dinamichna = true,
            Stoynost = _ => null,
        },

        // --- SEO (само при „мета: да“) ---------------------------------------
        new()
        {
            Klyuch = "meta_title",
            ImeNash = "Мета заглавие",
            ImeWooCommerce = "Мета: meta_title",
            Meta = true,
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : red.Product.MetaTitle,
        },
        new()
        {
            Klyuch = "meta_description",
            ImeNash = "Мета описание",
            ImeWooCommerce = "Мета: meta_description",
            Meta = true,
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : red.Product.MetaDescription,
        },

        // --- GPSR (чл. 19) — няма еквивалент навън, само наш формат ----------
        new()
        {
            Klyuch = "manufacturer_name",
            ImeNash = "Производител",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya
                ? null
                : Prazno(red.Product.ManufacturerName),
        },
        new()
        {
            Klyuch = "manufacturer_address",
            ImeNash = "Адрес на производителя",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya
                ? null
                : Prazno(red.Product.ManufacturerAddress),
        },
        new()
        {
            Klyuch = "eu_responsible_name",
            ImeNash = "Отговорно лице в ЕС",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : red.Product.EuResponsibleName,
        },
        new()
        {
            Klyuch = "eu_responsible_address",
            ImeNash = "Адрес на отговорното лице в ЕС",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya
                ? null
                : red.Product.EuResponsibleAddress,
        },
        new()
        {
            Klyuch = "safety_warnings",
            ImeNash = "Предупреждения за безопасност",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : red.Product.SafetyWarnings,
        },

        // --- Гравиране (Р49) — само наш формат -------------------------------
        new()
        {
            Klyuch = "engraving_allowed",
            ImeNash = "Гравиране разрешено",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya
                ? null
                : (red.Product.EngravingAllowed ? 1 : 0),
        },
        new()
        {
            Klyuch = "engraving_max_chars",
            ImeNash = "Гравиране – макс. знаци",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : red.Product.EngravingMaxChars,
        },
        new()
        {
            Klyuch = "engraving_price",
            ImeNash = "Гравиране – цена",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : red.Product.EngravingPrice,
        },
        new()
        {
            Klyuch = "engraving_extra_days",
            ImeNash = "Гравиране – дни доставка",
            Stoynost = red => red.Kind == ExportRowKind.Variaciya ? null : red.Product.EngravingExtraDays,
        },
    ];

    /// <summary>
    /// Редът на колоните в WooCommerce шаблона — редът от реалния експортен
    /// файл, по ключовете ни. Отделен списък, а не филтър върху All: нашият
    /// ред групира по смисъл, а WooCommerce има свой исторически ред, който
    /// чуждият импортер разпознава на око.
    /// </summary>
    private static readonly string[] WooCommerceRed =
    [
        "product_number",
        "row_kind",
        "sku",
        "gtin",
        "name",
        "wc_published",
        "wc_visibility",
        "short_description",
        "description",
        "sale_from",
        "sale_to",
        "in_stock",
        "stock",
        "low_stock",
        "wc_weight_kg",
        "length_cm",
        "width_cm",
        "height_cm",
        "sale_price",
        "price",
        "categories",
        "tags",
        "brands",
        "images",
        "parent",
        "upsells",
        "cross_sells",
        "sort_order",
        Atributi,
        "meta_title",
        "meta_description",
    ];

    private static readonly Dictionary<string, ExportColumn> PoKlyuch =
        All.ToDictionary(kolona => kolona.Klyuch, StringComparer.Ordinal);

    /// <summary>Колоната по ключ или null — профил може да носи ключ от стара версия.</summary>
    public static ExportColumn? Po(string klyuch) =>
        PoKlyuch.GetValueOrDefault(klyuch);

    /// <summary>
    /// Колоните по подразбиране за шаблон, в неговия ред и с неговите имена.
    /// Всичко остава редактируемо в профила — това е само началната отметка.
    /// </summary>
    public static IReadOnlyList<ExportColumn> ZaShablon(ExportTemplate shablon) => shablon switch
    {
        ExportTemplate.WooCommerce =>
            WooCommerceRed.Select(klyuch => PoKlyuch[klyuch]).ToList(),
        _ => All,
    };

    /// <summary>Името по подразбиране на колоната в дадения шаблон.</summary>
    public static string ImeZaShablon(ExportColumn kolona, ExportTemplate shablon) =>
        shablon == ExportTemplate.WooCommerce
            ? kolona.ImeWooCommerce ?? kolona.ImeNash
            : kolona.ImeNash;

    private static string? Spisak(IReadOnlyList<string> stoynosti) =>
        stoynosti.Count == 0 ? null : string.Join(", ", stoynosti);

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost;

    private static DateOnly? Den(DateTimeOffset? moment) =>
        moment is { } koga ? ShopTime.DateOf(koga) : null;

    private static ExportChislo? Chislo(decimal? stoynost) =>
        stoynost is { } chislo ? new ExportChislo(chislo) : null;
}
