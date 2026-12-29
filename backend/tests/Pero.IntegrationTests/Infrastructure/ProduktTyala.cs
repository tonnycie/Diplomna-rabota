namespace Pero.IntegrationTests.Infrastructure;

/// <summary>
/// Телата на продуктовата страница, както ги чете витрината. Отделни от
/// DTO-тата на приложението, по същата причина като
/// <see cref="KatalogKartaTyalo"/>: тест, който ползва същия тип, се променя
/// заедно с него и спира да пази формата на отговора.
/// </summary>
public sealed record ProduktSnimkaTyalo(
    Guid Id,
    Guid MediaAssetId,
    string? Role,
    string? RoleLabel,
    string Alt);

public sealed record ProduktOsStoynostTyalo(
    Guid Id,
    string Name,
    string? ShortLabel,
    string? SwatchHex,
    string? SwatchHex2,
    Guid? SwatchMediaAssetId,
    string State,
    bool Selected,

    // Към кой вариант води изборът на тази стойност. `null` при невъзможната
    // (Р76): тя е видима и неактивна.
    string? VariantSku);

public sealed record ProduktOsTyalo(
    Guid AttributeId,
    string Name,
    string Slug,
    string? HelpText,
    string Kind,
    ProduktOsStoynostTyalo[] Values);

public sealed record ProduktVariantTyalo(
    Guid Id,
    string? Sku,
    decimal Price,
    decimal PriceBgn,
    decimal? ReferencePrice,
    decimal? ReferencePriceBgn,
    int? DiscountPercent,
    int Stock,
    bool InStock,
    bool LowStock,
    Guid? ImageId,
    decimal? UnitPrice,
    int? PackSize,
    Dictionary<string, string> Axes,

    // Само при действаща промоция с край (Р202).
    DateTimeOffset? SaleEndsAt);

public sealed record VitrinaSvoystvoTyalo(string Label, string Value, bool IsHighlight);

public sealed record ProduktGrupaTyalo(string Name, VitrinaSvoystvoTyalo[] Rows);

public sealed record ProduktGraviraneTyalo(
    int? MaxChars,
    decimal? Price,
    decimal? PriceBgn,
    int? ExtraDays);

public sealed record ProduktPravnoTyalo(
    string ManufacturerName,
    string ManufacturerAddress,
    string? EuResponsibleName,
    string? EuResponsibleAddress,
    string? SafetyWarnings);

public sealed record VitrinaProduktTyalo(
    Guid Id,
    string Name,
    string Slug,
    string Url,
    string Kind,
    string KindLabel,
    string BrandName,
    string? BrandUrl,
    string? SeriesName,
    string? SeriesUrl,
    string? ShortDescription,

    // Текстът след „Прочети повече“ (Р197). `null`, когато няма какво да се крие.
    string? ShortDescriptionMore,

    // Без нито един етикет: за разметката към Google (Р198).
    string? ShortDescriptionText,
    string? Description,
    string? DescriptionMore,
    KatalogTrohaTyalo[] Breadcrumbs,
    ProduktSnimkaTyalo[] Gallery,
    Guid? ActiveImageId,
    ProduktOsTyalo[] Axes,
    ProduktVariantTyalo? Variant,
    bool HasVariantChoice,
    VitrinaSvoystvoTyalo[] Highlights,
    ProduktGrupaTyalo[] Specs,
    ProduktGraviraneTyalo? Engraving,
    ProduktPravnoTyalo Legal,
    KatalogKartaTyalo[] Compatible,
    KatalogKartaTyalo[] FitsWith,
    KatalogKartaTyalo[] Alternatives,
    string[] Sections,
    decimal? MinPrice,
    decimal? MaxPrice,
    bool AnyInStock,
    DateTimeOffset ServerNow,

    // „От по-висок клас“ (Р212).
    KatalogKartaTyalo[] Upsells,

    // Редицата „Вариации“ (Р221). По подразбиране празна, за да не пипа
    // старите тестове, които не я четат.
    ProduktVariaciyaTyalo[]? Variations = null);

/// <summary>Една връзка от редицата „Вариации“ (Р221).</summary>
public sealed record ProduktVariaciyaTyalo(
    Guid ProductId,
    string Name,
    string Url,
    Guid? ThumbMediaAssetId,
    bool Selected);
