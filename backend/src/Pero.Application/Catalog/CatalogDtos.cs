using Pero.Domain.Catalog;

namespace Pero.Application.Catalog;

/// <summary>
/// Мострата в картата: до пет кръгчета и „+N“ (решение Р68). Цветът идва от
/// вариантите на продукта, по оста, която е `Swatch` — тоест от същия
/// речник, който рисува селектора на продуктовата страница.
/// </summary>
public record CatalogSwatch(
    Guid AttributeValueId,
    string Name,
    string? SwatchHex,
    string? SwatchHex2,
    Guid? SwatchMediaAssetId,
    bool InStock);

/// <summary>
/// Един ред „свойство“ в картата: 1–3 от категорийните атрибути. Наборът е
/// на категорията (Р37) — картата не избира сама кои три неща да покаже,
/// защото за писалка важното е перото, а за патронче — броят в опаковка.
/// </summary>
public record CatalogCardSpec(string Label, string Value);

/// <summary>
/// Продуктовата карта. Един продукт се явява ВЕДНЪЖ (О26): списъкът е от
/// продукти, не от варианти — точно обратното на конкурента, където „с
/// кутия“ и „без кутия“ са два реда в решетката.
///
/// Какво НЕ влиза и защо:
/// — промоционална цена: зачертаната цена е законна само когато редовната е
///   най-ниската от последните 30 дни, а правилото се смята от
///   `ProductPriceHistory` в Етап 8. Карта, която зачертава цена без него, е
///   заблуждаваща реклама — по-добре никаква;
/// — оценка: няма отзиви до Етап 16, а О18 и О24 забраняват показване и
///   сортиране по стойност, която магазинът не притежава;
/// — етикети „Нов“, „Промо“, „Хит“: Етап 19 (III.Б).
///
/// `MinPriceBgn` и `MaxPriceBgn` се пресмятат на СЪРВЪРА, не в React:
/// страницата се рендира и без JavaScript (т. 1.5, Р67), значи левовете
/// трябва да са в HTML-а.
/// </summary>
public record CatalogCard(
    Guid Id,
    string Name,
    string Slug,
    string Url,
    string Kind,
    string BrandName,
    string? SeriesName,
    Guid? ImageMediaAssetId,
    string? ImageAlt,

    // Втората снимка — показва се при посочване на картата.
    Guid? HoverImageMediaAssetId,

    decimal? MinPrice,
    decimal? MaxPrice,
    decimal? MinPriceBgn,
    decimal? MaxPriceBgn,

    // Вярно значи „от 249,00 €“: вариантите се различават по цена (Р69).
    bool IsPriceRange,

    // Поне един активен вариант с наличност. Инак картата носи „Изчерпан“.
    bool InStock,

    IReadOnlyList<CatalogSwatch> Swatches,

    // Колко цвята НЕ се показват: „+3 цвята“.
    int MoreSwatches,

    IReadOnlyList<CatalogCardSpec> Specs);

/// <summary>Една троха: име и адрес. Трохите са каталожна пътека (секция 1).</summary>
public record CatalogCrumb(string Name, string Url);

/// <summary>
/// Плочка за подкатегория или съседна категория (секции 4 и 5). Носи брой
/// продукти, защото О13 иска плочката да е една зона за клик с ясно какво
/// има зад нея — „Писалки (0)“ е разочарование, което се вижда отвън.
/// </summary>
public record CatalogTile(
    string Name,
    string Slug,
    string Url,
    Guid? ImageMediaAssetId,
    int ProductCount);

/// <summary>
/// Една опция на филтър, с брой съвпадения. Yee и колектив (CHI 2003): 82
/// празни резултата без фасети срещу 26 с фасети — числото до опцията е
/// причината за разликата.
/// </summary>
public record CatalogFacetOption(
    string Value,
    string Label,
    string? ShortLabel,
    string? SwatchHex,
    string? SwatchHex2,
    Guid? SwatchMediaAssetId,
    int Count,

    // Нула съвпадения значи неактивна, не скрита (FacetRules.Aktivna).
    bool Enabled,

    bool Selected);

/// <summary>
/// Един филтър. `Key` е slug на атрибута или `cena` за ценовия (Р63).
/// `Kind` е видът на атрибута или `Price` — панелът рисува мостри за
/// `Swatch` и отметки за останалото.
/// </summary>
public record CatalogFacet(
    string Key,
    string Label,
    string? HelpText,
    string Kind,
    bool IsPromoted,
    bool IsCollapsed,
    IReadOnlyList<CatalogFacetOption> Options);

/// <summary>
/// Чип „приложен филтър“ с отделен ✕ (критерий 5). Носи и ключа, и
/// стойността, за да може страницата да махне ТОЧНО тази стойност, без да
/// губи останалите — това е разликата между чип и „Изчисти всички“.
/// </summary>
public record CatalogAppliedFilter(
    string Key,
    string Value,
    string FacetLabel,
    string Label);

/// <summary>
/// Една подредба в падащото меню: ключът за адреса и етикетът. Менюто
/// показва текущата стойност и не съдържа опция „Подреди по“ (Р65).
/// </summary>
public record CatalogSortOption(string Value, string Label, bool Selected);

/// <summary>
/// Цялата категорийна страница — или страницата с резултати от търсене:
/// формата е една и съща, защото решетката, филтрите и подредбата са едни и
/// същи. Разликата е само какво стои в главата.
///
/// Един отговор, не шест: страницата има нужда от всичко това наведнъж, а
/// шест заявки от браузъра биха значели шест пъти по-дълго до първото
/// рисуване — и невъзможност същият отговор да се рендира на сървъра (Р67).
/// </summary>
public record CatalogListPage(
    // Главата: заглавие, въведение, адрес. При търсене `Title` е заявката.
    string Title,
    string? Intro,
    string? BelowContent,
    string Path,
    Guid? CategoryId,

    // Логото на марката, когато обхватът е марка (Етап 4 на задачата
    // „Марки“); другите обхвати нямат лого и полето е null.
    Guid? LogoMediaAssetId,

    IReadOnlyList<CatalogCrumb> Breadcrumbs,
    IReadOnlyList<CatalogTile> Subcategories,
    IReadOnlyList<CatalogTile> Siblings,
    IReadOnlyList<CatalogFacet> Facets,
    IReadOnlyList<CatalogAppliedFilter> Applied,
    IReadOnlyList<CatalogSortOption> Sorts,
    string Sort,

    IReadOnlyList<CatalogCard> Items,
    int Total,
    int Page,
    int PageSize,
    int Pages,

    // Празен резултат (Р70): три-четири продукта от категорията, за да не
    // праща страницата посетителя обратно в търсачката.
    IReadOnlyList<CatalogCard> Suggestions);

/// <summary>
/// Една подсказка от търсенето в хедъра: продукт, категория или марка.
///
/// `Kind` е за кода (`product`, `category`, `brand`), `Label` — за човека
/// („Писалка“, „Категория“, „Марка“). Двете са РАЗЛИЧНИ неща: макетът
/// показва етикета под името, а иконата се избира по вида. Един низ за двете
/// би направил или кода зависим от превода, или етикета неразбираем.
/// </summary>
public record CatalogSuggestion(
    string Kind,
    string Label,
    string Name,
    string Url,
    Guid? ImageMediaAssetId,
    decimal? Price,
    decimal? PriceBgn);

/// <summary>
/// Подсказките: до 5 продукта, до 3 категории, до 3 марки. Трите списъка са
/// отделни, защото хедърът ги рисува в три групи със заглавия — един общ
/// списък би смесил „Писалки“ и „Писалка Lamy Safari“ без да каже кое е кое.
/// </summary>
public record CatalogSuggestions(
    IReadOnlyList<CatalogSuggestion> Products,
    IReadOnlyList<CatalogSuggestion> Categories,
    IReadOnlyList<CatalogSuggestion> Brands);

/// <summary>
/// Блоковете на началната страница с ГОТОВИ данни (решение Р59). Нови
/// продукти, категорийни плочки, марки. Промоционалните блокове искат
/// етикети (Етап 19), а „най-продавани“ иска поръчки (Етап 13) — половин
/// начална страница с измислени данни би трябвало да се пренапише два пъти.
/// </summary>
public record CatalogHome(
    IReadOnlyList<CatalogCard> NewProducts,
    IReadOnlyList<CatalogTile> Categories,
    IReadOnlyList<CatalogTile> Brands);
