using System.Text.Json.Serialization;

namespace Pero.Application.Catalog;

/// <summary>
/// Ред от таблицата с продукти. Носи и пресметнатото за вариантите — цена
/// „от–до“, обща наличност, под прага ли е — защото панелът показва точно
/// него, а не продукта сам.
///
/// Полетата за скритите колони идват също: отметката в панела показва колона
/// веднага и без нова заявка (Р172).
/// </summary>
public record ProductListItem(
    Guid Id,
    string Name,
    string Slug,
    string Kind,
    string Status,
    Guid CategoryId,
    string CategoryName,
    Guid BrandId,
    string BrandName,
    string? SeriesName,
    Guid? MainImageMediaAssetId,
    int VariantCount,
    decimal? MinPrice,
    decimal? MaxPrice,
    int TotalStock,
    bool BelowThreshold,
    DateTimeOffset CreatedAt,

    // Празно значи, че магазинът ползва SEO шаблона.
    string? MetaTitle,
    string? MetaDescription,

    // Броят е на вариантите с номер, и на изключените: търсенето ги намира.
    string? FirstSku,
    int SkuCount,

    // Всички закачени тагове, и изключените.
    IReadOnlyList<string> TagNames,

    // Поредният номер: панелът го показва като „ID“ (Р177).
    int Number,

    // `false`, когато нито един активен вариант не се следи (Р207). Тогава
    // `TotalStock` е 0, но не значи „изчерпан“.
    bool TracksStock);

/// <summary>Една липса за публикуване: полето и обяснението.</summary>
public record ProductPublishGapDto(string Field, string Message);

public record ProductDetail(
    Guid Id,
    string Name,
    string Slug,
    string Kind,
    string Status,
    Guid CategoryId,
    string CategoryName,
    Guid BrandId,
    string BrandName,
    Guid? ProductSeriesId,
    string? SeriesName,
    string ShortDescription,
    string Description,
    string? MetaTitle,
    string? MetaDescription,
    string ManufacturerName,
    string ManufacturerAddress,
    string? EuResponsibleName,
    string? EuResponsibleAddress,
    string? SafetyWarnings,
    bool EngravingAllowed,
    int? EngravingMaxChars,
    decimal? EngravingPrice,
    int? EngravingExtraDays,
    IReadOnlyList<Guid> TagIds,
    DateTimeOffset? PublishedAt,
    int SortOrder,

    // Какво липсва, за да бъде публикуван. Връща се и при чернова, и при
    // публикуван продукт: екранът показва лентата „остават три неща“, без да
    // трябва да пита втори път.
    IReadOnlyList<ProductPublishGapDto> PublishGaps,

    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,

    // Една цена за целия продукт (Р201, Р204). `null` само без нито един вариант.
    ProductPricing? Pricing,

    // Часът на сървъра: екранът смята оставащото време спрямо него, а не спрямо
    // часовника на машината (Р202).
    DateTimeOffset ServerNow,

    // `null`, когато вариантите не са точно един (Р208). Продуктът се чете и от
    // редактора, затова тук няма доставна цена и доставчик (Р209).
    ProductInventory? Inventory,
    ProductStockSummary StockSummary,

    // По същото правило като `Inventory` (Р214).
    ProductShipping? Shipping,

    // Има ли продуктът група вариации (Р223). НАЙ-ОТЗАД: записите се четат
    // по позиция. По това поле менюто „Вид на продукта“ избира опцията си
    // още при зареждане, без да чака табът да прочете списъка.
    bool HasVariations = false,

    // Кога е насрочен да излезе (Р225); само при статус „Насрочен“. Също
    // НАЙ-ОТЗАД, по същата причина.
    DateTimeOffset? ScheduledFor = null,

    // Всички категории и марки на продукта (Р229), основната включително.
    // Услугата ги попълва винаги; подразбирането е само заради позиционното
    // четене на записа — както при `HasVariations` и `ScheduledFor`.
    IReadOnlyList<Guid>? CategoryIds = null,
    IReadOnlyList<Guid>? BrandIds = null);

/// <summary>
/// „Доставка“ на продукт с един вариант (Р214): тегло в грамове, размери в
/// сантиметри. `null` в поле значи „не е мерено“.
/// </summary>
/// <param name="ShippingClassId">
/// Класът за доставка (Р318), НАЙ-ОТЗАД. Празният се пропуска в отговора: продукт
/// без клас връща буква по буква същото като преди класовете, а за панела
/// липсващото и `null` са едно — „без клас“.
/// </param>
public record ProductShipping(
    Guid VariantId,
    int? WeightGrams,
    decimal? LengthCm,
    decimal? WidthCm,
    decimal? HeightCm,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? ShippingClassId = null);

/// <summary>
/// „Инвентар“ на продукт с един вариант (Р205–Р210). Без следене трите числа са
/// `null`: старото не значи нищо.
/// </summary>
public record ProductInventory(
    Guid VariantId,
    string? Sku,
    string? Gtin,
    string? Mpn,
    bool TrackStock,
    int? OnShelf,
    int? Reserved,
    int? ForSale,
    int? LowStockThreshold,
    string StockStatus,
    DateOnly? ExpectedOn);

/// <summary>
/// Кутията „Наличност“. При няколко варианта числата са сборът на активните,
/// както в колоната на списъка.
/// </summary>
/// <param name="State">Едно от `StockState`.</param>
/// <param name="VariantCount">Всички варианти, и изключените.</param>
/// <param name="SoldLast30Days">По правилото за приход (Р160), по дата на поръчката.</param>
public record ProductStockSummary(
    bool Tracked,
    string State,
    int VariantCount,
    int? ForSale,
    int? Reserved,
    int? OnShelf,
    int SoldLast30Days,
    DateOnly? ExpectedOn);

/// <summary>
/// Цената на продукта. Датите са за полетата в панела, по български ден;
/// моментите са за броенето (Р202).
/// </summary>
public record ProductPricing(
    decimal Price,
    decimal? SalePrice,
    DateOnly? SaleFrom,
    DateOnly? SaleTo,
    DateTimeOffset? SaleStartsAt,
    DateTimeOffset? SaleEndsAt,

    // Вариантите сега са с различни цени и записът ще ги изравни (Р204). Панелът
    // го казва, преди да се натисне бутонът.
    bool PriceVaries);

/// <summary>
/// Резултатът от опит за публикуване.
///
/// Опитът винаги УСПЯВА — проверката е свършила работата си. Дали продуктът е
/// публикуван, е отговор, не грешка. Затова състоянието е в резултата, а не в
/// код на отказ: липсващите полета не са повреда в заявката.
/// </summary>
public record ProductPublishOutcome(
    bool Published,
    ProductDetail Product,
    IReadOnlyList<ProductPublishGapDto> Gaps);

/// <summary>
/// Смяна на статус от лентата (Р224): „Чернова“, „Очакваща преглед“,
/// „Публична“ или насрочване. `ScheduledFor` върви точно със `Scheduled` —
/// валидаторът отказва и липсата, и излишъка.
/// </summary>
public record ProductStatusChangeRequest(string Status, DateTimeOffset? ScheduledFor = null);

/// <summary>
/// Резултатът от смяната на статус. Като при публикуването: непълният продукт
/// не е повредена заявка, а отговор — `Applied` е лъжа и `Gaps` изброява
/// липсите, които контролерът връща както при `/publish`.
/// </summary>
public record ProductStatusOutcome(
    bool Applied,
    ProductDetail Product,
    IReadOnlyList<ProductPublishGapDto> Gaps);

/// <summary>
/// Общото между създаването и промяната. Съществува само за да не се пишат
/// правилата за гравирането два пъти и да се разминат при първата промяна.
/// </summary>
public interface IGravirane
{
    bool EngravingAllowed { get; }

    int? EngravingMaxChars { get; }

    decimal? EngravingPrice { get; }

    int? EngravingExtraDays { get; }
}

/// <summary>
/// Общото по наборите категории и марки (Р229) между създаването и промяната —
/// по същата причина като <see cref="IGravirane"/>: правилата да се напишат
/// веднъж и за двете заявки.
/// </summary>
public interface INabori
{
    Guid CategoryId { get; }

    Guid BrandId { get; }

    IReadOnlyList<Guid>? CategoryIds { get; }

    IReadOnlyList<Guid>? BrandIds { get; }
}

public record ProductCreateRequest(
    string Name,
    string? Slug,
    string Kind,
    Guid CategoryId,
    Guid BrandId,
    Guid? ProductSeriesId,
    string? ShortDescription,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    string? ManufacturerName,
    string? ManufacturerAddress,
    string? EuResponsibleName,
    string? EuResponsibleAddress,
    string? SafetyWarnings,
    bool EngravingAllowed,
    int? EngravingMaxChars,
    decimal? EngravingPrice,
    int? EngravingExtraDays,
    IReadOnlyList<Guid>? TagIds,

    // Първият вариант. Всеки продукт има поне един (Р40), затова той се
    // създава заедно с продукта — празните полета са законни при чернова и се
    // искат при публикуване.
    string? Sku,
    decimal? Price,
    int? Stock,

    // Дублиране (Р180): галерията, вариантите, спецификациите и съвместимостта
    // се копират от този продукт. Когато той има повече от един вариант, трите
    // полета горе не се четат.
    Guid? CopyFromId = null,

    // Пълните набори категории и марки (Р229). `null` значи „само основната“:
    // наборът става `{ CategoryId }` / `{ BrandId }`, затова старите извиквания
    // без списъци остават валидни. Подаденият списък е ПЪЛНИЯТ набор и трябва
    // да съдържа основната. НАЙ-ОТЗАД: записите се четат по позиция.
    IReadOnlyList<Guid>? CategoryIds = null,
    IReadOnlyList<Guid>? BrandIds = null) : IGravirane, INabori;

/// <summary>`SortOrder` празен значи „остави както е“ — иначе PUT без полето мести продукта.</summary>
public record ProductUpdateRequest(
    string Name,
    string? Slug,
    string Kind,
    Guid CategoryId,
    Guid BrandId,
    Guid? ProductSeriesId,
    string? ShortDescription,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    string? ManufacturerName,
    string? ManufacturerAddress,
    string? EuResponsibleName,
    string? EuResponsibleAddress,
    string? SafetyWarnings,
    bool EngravingAllowed,
    int? EngravingMaxChars,
    decimal? EngravingPrice,
    int? EngravingExtraDays,
    IReadOnlyList<Guid>? TagIds,
    int? SortOrder,

    // Празно значи „не пипай цената“ (Р201): страница, отворена от сутринта, не
    // бива да върне старата.
    ProductPricingRequest? Pricing = null,

    // Празно значи „не пипай инвентара“ (Р208).
    ProductInventoryRequest? Inventory = null,

    // Празно значи „не пипай доставката“ (Р214).
    ProductShippingRequest? Shipping = null,

    // Пълните набори категории и марки (Р229), както при създаването: `null`
    // значи „само основната“. НАЙ-ОТЗАД: записите се четат по позиция.
    IReadOnlyList<Guid>? CategoryIds = null,
    IReadOnlyList<Guid>? BrandIds = null) : IGravirane, INabori;

/// <summary>
/// Теглото и размерите на единствения вариант (Р214). Тук `null` в поле значи
/// „изчисти го“.
/// </summary>
/// <param name="WeightGrams">
/// Приема и дробно число, само за да получи то обяснението от валидатора, а не
/// техническия отказ на JSON четеца. Записва се цяло.
/// </param>
/// <param name="ShippingClassId">Класът (Р318), НАЙ-ОТЗАД; празно значи „без клас“.</param>
public record ProductShippingRequest(
    decimal? WeightGrams,
    decimal? LengthCm,
    decimal? WidthCm,
    decimal? HeightCm,
    Guid? ShippingClassId = null);

/// <summary>Инвентарът на единствения вариант (Р208).</summary>
/// <param name="TrackStock">
/// Задължително. Пропуснато, то би се прочело като „спри следенето“.
/// </param>
/// <param name="OnShelf">Преброеното на рафта. `null` значи „не пипай количеството“.</param>
/// <param name="SeenOnShelf">
/// Рафтът, който е стоял на екрана, когато човекът е започнал да го сменя. `null`
/// значи „не сверявай“.
/// </param>
public record ProductInventoryRequest(
    string? Sku,
    string? Gtin,
    string? Mpn,
    [property: JsonRequired] bool TrackStock,
    int? OnShelf,
    int? SeenOnShelf,
    string? Reason,
    int? LowStockThreshold,
    string? StockStatus,
    DateOnly? ExpectedOn);

/// <summary>
/// Цената от „Основни“ (Р201). Дни, не моменти: превръщането е на сървъра
/// (Р202). `Price` е незадължителна само тук, за да получи празното поле свой
/// отказ, а не технически.
/// </summary>
public record ProductPricingRequest(
    decimal? Price,
    decimal? SalePrice,
    DateOnly? SaleFrom,
    DateOnly? SaleTo);

/// <summary>
/// Броячите над таблицата с продукти (Р173, Р176, Р178, Р224): по един за
/// всяко състояние. `All` е всичко без кошчето — тоест точно онова, което
/// списъкът показва без филтър, и включва и очакващите преглед, и
/// насрочените. Новите броячи са НАЙ-ОТЗАД: записите се четат по позиция.
/// </summary>
public record ProductCounts(
    int All,
    int Published,
    int Drafts,
    int Hidden,
    int Discontinued,
    int Trashed,
    int PendingReview = 0,
    int Scheduled = 0);

public record ProductTrashRequest(IReadOnlyList<Guid> Ids);

/// <summary>
/// Колко са преместени и колко са прескочени. Прескочен е непознатият и вече
/// преместеният: двама служители може да чистят един и същ списък, а това не е
/// грешка на нито един от тях.
/// </summary>
public record ProductTrashResult(int Moved, int Skipped);

/// <summary>
/// Изтрит ли е продуктът. `false` не е отказ: той е поръчван или има движение в
/// склада и затова е отишъл при изчерпаните (Р178).
/// </summary>
public record ProductDeleteResult(bool Deleted);

/// <summary>
/// Полетата, по които сървърът подрежда. Непознато поле получава 400, не тиха
/// подредба по подразбиране — както при марките, таговете и атрибутите.
/// </summary>
public static class ProductSortFields
{
    public const string Name = "name";
    public const string Slug = "slug";
    public const string Price = "price";
    public const string Stock = "stock";
    public const string Status = "status";
    public const string SortOrder = "sortOrder";
    public const string CreatedAt = "createdAt";

    public static readonly string[] Vsichki =
        [Name, Slug, Price, Stock, Status, SortOrder, CreatedAt];
}

public class ProductQuery
{
    public string? Search { get; init; }

    public Guid? CategoryId { get; init; }

    /// <summary>
    /// Включва и подкатегориите. Ползва материализирания път от Етап 3:
    /// „Писалки“ показва и онова в „Писалки / Lamy“. Без него филтърът по
    /// категория лъже всеки път, когато дървото има повече от едно ниво.
    /// </summary>
    public bool IncludeSubcategories { get; init; }

    public Guid? BrandId { get; init; }

    public Guid? TagId { get; init; }

    public string? Kind { get; init; }

    public string? Status { get; init; }

    /// <summary>Само продуктите с вариант под прага за ниска наличност.</summary>
    public bool? LowStock { get; init; }

    /// <summary>
    /// Само продуктите, свързани в група вариации (Р221) — попъпът на „Анализи →
    /// Вариации“. Без него (и с `false`) списъкът е както досега.
    /// </summary>
    public bool? HasVariations { get; init; }

    public string? Sort { get; init; }

    public bool Desc { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}
