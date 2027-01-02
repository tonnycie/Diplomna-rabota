namespace Pero.IntegrationTests.Infrastructure;

/// <summary>
/// Телата на публичния каталог, както ги чете витрината. Отделни от DTO-тата
/// на приложението нарочно: тестът трябва да падне, когато формата на
/// отговора се промени, а споделен тип би се променил заедно с нея и нямаше
/// да каже нищо.
/// </summary>
public sealed record KatalogMostraTyalo(
    Guid AttributeValueId,
    string Name,
    string? SwatchHex,
    string? SwatchHex2,
    Guid? SwatchMediaAssetId,
    bool InStock);

public sealed record KatalogSvoystvoTyalo(string Label, string Value);

public sealed record KatalogKartaTyalo(
    Guid Id,
    string Name,
    string Slug,
    string Url,
    string Kind,
    string BrandName,
    string? SeriesName,
    Guid? ImageMediaAssetId,
    string? ImageAlt,
    Guid? HoverImageMediaAssetId,
    decimal? MinPrice,
    decimal? MaxPrice,
    decimal? MinPriceBgn,
    decimal? MaxPriceBgn,
    bool IsPriceRange,
    bool InStock,
    KatalogMostraTyalo[] Swatches,
    int MoreSwatches,
    KatalogSvoystvoTyalo[] Specs);

public sealed record KatalogTrohaTyalo(string Name, string Url);

public sealed record KatalogPlochkaTyalo(
    string Name,
    string Slug,
    string Url,
    Guid? ImageMediaAssetId,
    int ProductCount);

public sealed record KatalogOpciyaTyalo(
    string Value,
    string Label,
    string? ShortLabel,
    string? SwatchHex,
    string? SwatchHex2,
    Guid? SwatchMediaAssetId,
    int Count,
    bool Enabled,
    bool Selected);

public sealed record KatalogFasetTyalo(
    string Key,
    string Label,
    string? HelpText,
    string Kind,
    bool IsPromoted,
    bool IsCollapsed,
    KatalogOpciyaTyalo[] Options);

public sealed record KatalogChipTyalo(
    string Key,
    string Value,
    string FacetLabel,
    string Label);

public sealed record KatalogPodredbaTyalo(string Value, string Label, bool Selected);

public sealed record KatalogStranicaTyalo(
    string Title,
    string? Intro,
    string? BelowContent,
    string Path,
    Guid? CategoryId,
    Guid? LogoMediaAssetId,
    KatalogTrohaTyalo[] Breadcrumbs,
    KatalogPlochkaTyalo[] Subcategories,
    KatalogPlochkaTyalo[] Siblings,
    KatalogFasetTyalo[] Facets,
    KatalogChipTyalo[] Applied,
    KatalogPodredbaTyalo[] Sorts,
    string Sort,
    KatalogKartaTyalo[] Items,
    int Total,
    int Page,
    int PageSize,
    int Pages,
    KatalogKartaTyalo[] Suggestions);

public sealed record KatalogPodskazkaTyalo(
    string Kind,
    string Label,
    string Name,
    string Url,
    Guid? ImageMediaAssetId,
    decimal? Price,
    decimal? PriceBgn);

public sealed record KatalogPodskazkiTyalo(
    KatalogPodskazkaTyalo[] Products,
    KatalogPodskazkaTyalo[] Categories,
    KatalogPodskazkaTyalo[] Brands);

public sealed record KatalogNachalnaTyalo(
    KatalogKartaTyalo[] NewProducts,
    KatalogPlochkaTyalo[] Categories,
    KatalogPlochkaTyalo[] Brands);
