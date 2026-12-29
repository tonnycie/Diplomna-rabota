namespace Pero.Domain.Feeds;

/// <summary>
/// Базовият фид модел (`03-facebook-feed.md`): един ред = ЕДИН ВАРИАНТ, с
/// `item_group_id` = продукта (решение 2). Общ за Google, Meta и TikTok —
/// разликите са имена и стойности и живеят в <see cref="FeedDialect"/>.
///
/// Всичко тук е вече сметнато и форматирано ТЕКСТОВО освен цените: валутата
/// се залепя от писача („44.57 EUR“ — стойност + ISO код, както Google иска).
/// </summary>
public sealed record FeedItem(
    string Id,
    string Title,
    string Description,
    string Link,
    string? ImageLink,
    IReadOnlyList<string> AdditionalImageLinks,
    decimal Price,
    decimal? SalePrice,

    /// <summary>Периодът на промоцията: „начало/край“ в ISO 8601, или null.</summary>
    string? SalePriceEffectiveDate,

    /// <summary>По логиката на витрината (StockAvailability), не по суровите колони.</summary>
    bool InStock,
    string? Brand,
    string? Gtin,
    string? Mpn,
    string? ItemGroupId,

    /// <summary>Нашият категориен път („А &gt; Б“) — `product_type`.</summary>
    string? ProductType,

    /// <summary>Едната обща стойност за магазина (решение 1), или null.</summary>
    string? GoogleProductCategory,

    /// <summary>Тегло за доставка в килограми, или null.</summary>
    decimal? ShippingWeightKg);
