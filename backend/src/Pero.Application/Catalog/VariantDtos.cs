namespace Pero.Application.Catalog;

/// <summary>Стойността на варианта по една ос: за бутона в селектора.</summary>
public record VariantAxisValue(
    Guid AttributeId,
    string AttributeName,
    Guid AttributeValueId,
    string ValueName,
    string? ShortLabel,
    string? SwatchHex,
    string? SwatchHex2);

public record ProductVariantItem(
    Guid Id,
    Guid ProductId,
    string? Sku,
    string AxisKey,
    decimal Price,
    decimal? SalePrice,
    DateTimeOffset? SaleStartsAt,
    DateTimeOffset? SaleEndsAt,
    int Stock,
    int? LowStockThreshold,
    Guid? ProductImageId,
    int? PackSize,
    bool IsActive,
    int SortOrder,
    IReadOnlyList<VariantAxisValue> Axes);

public record VariantPriceHistoryItem(
    DateTimeOffset ChangedAt,
    decimal Price,
    decimal? SalePrice,
    Guid? ChangedByUserId,

    // Записаният период (Р203). Празен е и при ред отпреди M0020: тогава никой
    // не го е пазил.
    DateTimeOffset? SaleStartsAt,
    DateTimeOffset? SaleEndsAt);

/// <summary>Една ос в заявката: атрибутът и стойността по него.</summary>
public record VariantAxisInput(Guid AttributeId, Guid AttributeValueId);

public record VariantCreateRequest(
    string? Sku,
    decimal Price,
    decimal? SalePrice,
    DateTimeOffset? SaleStartsAt,
    DateTimeOffset? SaleEndsAt,
    int Stock,
    int? LowStockThreshold,
    Guid? ProductImageId,
    int? PackSize,
    bool IsActive,
    IReadOnlyList<VariantAxisInput>? Axes) : ICenaNaVariant;

/// <summary>`SortOrder` празен значи „остави както е“.</summary>
public record VariantUpdateRequest(
    string? Sku,
    decimal Price,
    decimal? SalePrice,
    DateTimeOffset? SaleStartsAt,
    DateTimeOffset? SaleEndsAt,
    int Stock,
    int? LowStockThreshold,
    Guid? ProductImageId,
    int? PackSize,
    bool IsActive,
    int? SortOrder,
    IReadOnlyList<VariantAxisInput>? Axes) : ICenaNaVariant;

/// <summary>Една ос за матрицата: атрибутът и избраните стойности по него.</summary>
public record VariantAxisSelection(Guid AttributeId, IReadOnlyList<Guid> ValueIds);

/// <summary>
/// Матрицата: декартовото произведение на избраните оси.
///
/// Отделна точка от създаването по един, защото прави до двайсет реда наведнъж
/// и трябва да КАЖЕ колко са станали и кои е прескочила — инак редакторът
/// натиска бутона, вижда девет реда вместо дванайсет и не знае защо.
/// </summary>
public record VariantGenerateRequest(
    IReadOnlyList<VariantAxisSelection> Axes,
    decimal? Price,
    int? Stock,

    // Основа за артикулните номера: „PSP“ дава „PSP-1“, „PSP-2“. Празно
    // значи без номера — публикуването ще ги поиска, а доставчикът често ги
    // дава по-късно.
    string? SkuPrefix);

public record VariantGenerateResult(
    int Created,
    int Skipped,
    int RemovedEmpty,
    IReadOnlyList<ProductVariantItem> Variants);

public record VariantReorderRequest(IReadOnlyList<Guid> Ids);
