namespace Pero.Application.Catalog;

/// <summary>
/// Една снимка от галерията. Ролята излиза в отговора, защото екранният четец
/// я ползва за етикет, когато снимката няма свой: „мащабна референция“ казва
/// повече от „снимка 3 от 7“.
/// </summary>
public record ProductGalleryImage(
    Guid Id,
    Guid MediaAssetId,
    string? Role,
    string? RoleLabel,
    string Alt);

/// <summary>
/// Една стойност в селектора на ос. Състоянието идва от
/// <see cref="Pero.Domain.Catalog.VariantMatrix"/> и е трояко нарочно:
/// „невъзможно“ и „изчерпано“ се рисуват различно (Р76).
/// </summary>
public record ProductAxisValue(
    Guid Id,
    string Name,
    string? ShortLabel,
    string? SwatchHex,
    string? SwatchHex2,
    Guid? SwatchMediaAssetId,

    // "Available" · "OutOfStock" · "Impossible"
    string State,

    bool Selected,

    // Артикулният номер на варианта, към който води ИЗБОРЪТ на тази стойност
    // (Р75). Строи се тук, а не в изгледа: правилото иска матрицата, а два
    // преписа на него — в Razor и в React — се разминават при първото
    // непълно съчетание. `null` при невъзможна стойност.
    string? VariantSku);

/// <summary>
/// Една ос на вариация, с бутоните си. `HelpText` е помощният текст на
/// атрибута (Р31) — това е секция 11 „помощ при избора“ от проучването, и
/// данните ѝ съществуват от Етап 4; тук им се дава място.
/// </summary>
public record ProductAxis(
    Guid AttributeId,
    string Name,
    string Slug,
    string? HelpText,
    string Kind,
    IReadOnlyList<ProductAxisValue> Values);

/// <summary>
/// Избраният вариант: всичко, което се сменя при натискане на бутон.
///
/// Цената е на варианта (Р40), значи и зачертаната цена е на варианта: един
/// и същ продукт може да има намален цвят и ненамален.
/// </summary>
public record ProductVariantView(
    Guid Id,
    string? Sku,
    decimal Price,
    decimal PriceBgn,

    // Правилото за 30 дни (Р78). `null` значи „не се полага зачертано“, а не
    // „няма намаление“ — разликата е важна и се изчислява в домейна.
    decimal? ReferencePrice,
    decimal? ReferencePriceBgn,
    int? DiscountPercent,

    int Stock,
    bool InStock,
    bool LowStock,
    Guid? ImageId,

    // Цена за мерна единица (Р50), когато опаковката я позволява. В списък с
    // параметри на record стои `//`, не `///`: XML коментар там дава CS1587,
    // а проектът е с `TreatWarningsAsErrors`.
    decimal? UnitPrice,
    int? PackSize,

    IReadOnlyDictionary<string, string> Axes,

    // До кога важи промоцията (Р202): само когато важи СЕГА и има край.
    // Насрочената не излиза: кога предстои намаление, не е публично.
    DateTimeOffset? SaleEndsAt,

    // Таванът за полето „количество“ (Р207). Витрината не го смята от `Stock`:
    // без следене то е 0, а се продава.
    int MaxQuantity,

    // За данните към Google (Р210).
    string? Gtin,
    string? Mpn);

/// <summary>
/// Една връзка от редицата „Вариации“ (Р221): член на групата, като
/// САМОСТОЯТЕЛЕН продукт със своя страница. Миниатюрата е главната снимка
/// на члена — същото четене като при картите; кликът води към `Url`, не
/// сменя снимка на място. `Selected` бележи текущия продукт в редицата.
/// </summary>
public record ProductVariationLink(
    Guid ProductId,
    string Name,
    string Url,
    Guid? ThumbMediaAssetId,
    bool Selected);

/// <summary>Ред от таблицата със спецификации.</summary>
public record ProductSpecRow(string Label, string Value, bool IsHighlight);

/// <summary>
/// Група спецификации. Групата идва от `AttributeGroups` (Етап 4) и е само за
/// показване — ред без група отива в „Общи“.
/// </summary>
public record ProductSpecGroup(string Name, IReadOnlyList<ProductSpecRow> Rows);

/// <summary>
/// Гравирането (секция 5). Тук то е ВИДИМО и обясняващо, но без бутон:
/// конфигураторът пише в количката, а количката е Етап 10.
///
/// Показва се пълно нарочно. Baymard: 78% от сайтовете не показват подаръчни
/// опции на продуктовата страница, а потребителят не добавя продукта, ако не
/// знае, че опцията съществува. При гравирането аргументът е по-силен —
/// то е причината за покупката, а не допълнение към нея.
/// </summary>
public record ProductEngraving(
    int? MaxChars,
    decimal? Price,
    decimal? PriceBgn,
    int? ExtraDays);

/// <summary>
/// Правното съдържание (секция 14). Чл. 19 от Регламент (ЕС) 2023/988, в сила
/// от 13.12.2024: производител, отговорно лице в ЕС и предупреждения за
/// безопасност. Етап 5 ги прави условие за публикуване (Р42); тук се показват.
/// </summary>
public record ProductLegal(
    string ManufacturerName,
    string ManufacturerAddress,
    string? EuResponsibleName,
    string? EuResponsibleAddress,
    string? SafetyWarnings);

/// <summary>
/// Цялата продуктова страница с ЕДНА заявка (решение Р74).
///
/// Дълг 14 от Етап 5 се закрива тук: `ProductDetail` е админският изглед и не
/// носи галерията, вариантите и спецификациите наведнъж. Витрината не може да
/// ги взима с четири заявки от браузъра — страницата би се сглобявала пред
/// очите на посетителя, а пласт I от проучването не се разкъсва.
///
/// `Sections` носи кои секции се показват (матрицата 11.3): изчислява се от
/// <see cref="Pero.Domain.Catalog.ProductSections"/>, за да не го смята всяко
/// рендиране наново и за да е еднакво в HTML-а и в React.
/// </summary>
public record ProductPage(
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

    // Двете описания са разделени на „Прочети повече“ (Р197): първата част се
    // вижда веднага, а `…More` чака бутона. `null` значи, че няма какво да се
    // крие. Дели сървърът, за да покажат React и Razor едно и също.
    string? ShortDescription,
    string? ShortDescriptionMore,

    // Цялото кратко описание без етикети, за разметката към Google (Р198).
    string? ShortDescriptionText,

    string? Description,
    string? DescriptionMore,

    IReadOnlyList<CatalogCrumb> Breadcrumbs,
    IReadOnlyList<ProductGalleryImage> Gallery,
    Guid? ActiveImageId,

    IReadOnlyList<ProductAxis> Axes,
    ProductVariantView? Variant,
    bool HasVariantChoice,

    IReadOnlyList<ProductSpecRow> Highlights,
    IReadOnlyList<ProductSpecGroup> Specs,

    ProductEngraving? Engraving,
    ProductLegal Legal,

    IReadOnlyList<CatalogCard> Compatible,
    IReadOnlyList<CatalogCard> FitsWith,
    IReadOnlyList<CatalogCard> Alternatives,

    IReadOnlyList<string> Sections,

    // Общият диапазон на продукта — за разметката `AggregateOffer` и за
    // заглавието, когато вариантите се различават по цена.
    decimal? MinPrice,
    decimal? MaxPrice,
    bool AnyInStock,

    // Черновата се ОТВАРЯ (редакторът я преглежда, преди да публикува), но
    // носи `noindex`. Самият `meta robots` се решава в `MetaRobots.Reshi` по
    // факта „публикуван“ — тук полето е, за да може витрината да каже на
    // редактора, че гледа чернова. Не се ползва за SEO: две места, които
    // решават едно и също, се разминават.
    bool IsDraft,

    // Часът, с който са сметнати цената и краят ѝ (Р202). Екранът мери
    // оставащото спрямо него: часовникът на клиента може да е сгрешен.
    DateTimeOffset ServerNow,

    // „От по-висок клас“ (Р212): избраното на ръка, само публикуваното.
    IReadOnlyList<CatalogCard> Upsells,

    // Членовете на групата вариации (Р221): само публикуваните, по общия
    // ред, включително текущия продукт. НАЙ-ОТЗАД: записите се четат по
    // позиция. Показва се при секция `VariantLinks`.
    IReadOnlyList<ProductVariationLink> Variations,

    // Кадрите за 360° изглед: адресите им по реда на въртене. Празен списък
    // значи „без бутон 360°“ — витрината не пита втори път. Пак НАЙ-ОТЗАД,
    // по същата причина.
    IReadOnlyList<string> SpinImageUrls);
