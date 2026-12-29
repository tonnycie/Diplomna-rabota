namespace Pero.Application.Catalog;

// --- Галерия --------------------------------------------------------------

/// <summary>
/// Един ред от галерията, както го чете панелът.
///
/// `LibraryAltText` е alt текстът от библиотеката, а `AltText` — този за
/// конкретния продукт. Връщат се и двата: панелът показва библиотечния като
/// заместващ текст в полето, за да се вижда какво ще отиде на страницата,
/// когато собственият остане празен.
/// </summary>
public record ProductImageItem(
    Guid Id,
    Guid MediaAssetId,
    int SortOrder,
    string? Role,
    string? AltText,
    string? LibraryAltText,
    string Url,
    string? ThumbUrl,
    int Width,
    int Height,

    // Вариантите, които показват тази снимка. Празно значи обща за продукта.
    // Панелът ги брои, за да каже защо махането на реда е отказано.
    IReadOnlyList<Guid> VariantIds,

    // Името на файла за човек: заглавието, а без него името при качването.
    // X-ът в галерията на лентата го казва (Р228). НАЙ-ОТЗАД: записите се
    // четат по позиция.
    string FileName = "");

/// <summary>Един ред в заявката. Празно `Id` значи нов ред.</summary>
public record ProductImageInput(
    Guid? Id,
    Guid MediaAssetId,
    string? Role,
    string? AltText);

/// <summary>
/// Цялата галерия наведнъж: редът в списъка е редът в галерията.
///
/// Същото съображение като при филтрите на категория и стойностите на
/// атрибут. Редакторът влачи миниатюрите и натиска запис веднъж; крайна точка
/// за един ред би значела, че подредбата зависи от това коя заявка е стигнала
/// първа, а падане по средата би оставило галерия с две главни снимки.
/// </summary>
public record ProductImagesRequest(IReadOnlyList<ProductImageInput> Images);

// --- 360° изглед ------------------------------------------------------------

/// <summary>
/// Един кадър от 360° галерията, както го чете панелът. По-прост от
/// <see cref="ProductImageItem"/>: без роля, без alt текст и без варианти —
/// кадърът е стъпка от завъртането, не самостоятелна снимка.
/// </summary>
public record ProductSpinImageItem(
    Guid Id,
    Guid MediaAssetId,
    int SortOrder,
    string Url,
    string? ThumbUrl,
    int Width,
    int Height,

    // Името на файла за човек: заглавието, а без него името при качването.
    // X-ът в секцията го казва, както при галерията (Р228).
    string FileName);

/// <summary>Един ред в заявката. Празно `Id` значи нов кадър.</summary>
public record ProductSpinImageInput(
    Guid? Id,
    Guid MediaAssetId);

/// <summary>
/// Всички кадри наведнъж: редът в списъка е редът на въртене. Празен списък
/// маха всички кадри — 360° изгледът е по избор и „никакви“ е законно
/// състояние, за разлика от галерията с главната снимка.
/// </summary>
public record ProductSpinImagesRequest(IReadOnlyList<ProductSpinImageInput> Images);

// --- Спецификации ---------------------------------------------------------

/// <summary>
/// Една стойност на спецификация: или от речника на атрибута, или сурова.
/// Точно едната е попълнена — проверка и в базата (Р43).
/// </summary>
public record ProductSpecValue(
    Guid? AttributeValueId,
    string? ValueName,
    string? ShortLabel,
    string? SwatchHex,
    string? SwatchHex2,
    string? RawValue);

/// <summary>
/// Един атрибут със стойностите му за този продукт. Един ред на АТРИБУТ, не
/// на стойност: „материал: месинг и лак“ е едно свойство с две стойности и
/// панелът рисува един контрол за него.
/// </summary>
public record ProductSpecItem(
    Guid AttributeId,
    string Name,
    string Slug,
    string InputKind,
    string? Unit,
    Guid? AttributeGroupId,
    string? GroupName,
    int GroupSortOrder,
    int SortOrder,

    // Атрибутът е в набора на категорията. Невярно значи стойност, останала
    // от предишна категория: продуктът е преместен, а стойността е още тук.
    // Връща се нарочно, за да я види редакторът и да реши — тихото триене
    // при преместване би изхвърлило работа без следа.
    bool InCategorySet,

    // Акцент (Р80): показва ли се това свойство в блока „Накратко“ над
    // описанието. Отметката е на АТРИБУТА за този продукт, не на отделната
    // стойност — „материал: месинг и лак“ е един акцент с две стойности.
    bool IsHighlight,

    IReadOnlyList<ProductSpecValue> Values);

/// <summary>
/// Спецификациите на продукта. Наборът е онзи на категорията му (Р37), затова
/// отговорът носи и от кого е наследен — панелът го показва както на екрана
/// на самата категория.
/// </summary>
public record ProductSpecsResult(
    Guid ProductId,
    Guid CategoryId,
    Guid? InheritedFromCategoryId,
    string? InheritedFromName,
    IReadOnlyList<ProductSpecItem> Specs);

/// <summary>Един ред в заявката: атрибутът и едната от двете стойности.</summary>
public record ProductSpecInput(
    Guid AttributeId,
    Guid? AttributeValueId,
    string? RawValue,

    // Акцент (Р80). Панелът го праща с ВСЕКИ ред на атрибута: отметката е на
    // атрибута, а редовете са по стойност, значи половин атрибут отметнат е
    // невъзможно състояние и не бива да се пише.
    bool IsHighlight = false);

/// <summary>Всички спецификации наведнъж. Празен списък значи „никакви“.</summary>
public record ProductSpecsRequest(IReadOnlyList<ProductSpecInput> Specs);

// --- Съвместимост ---------------------------------------------------------

/// <summary>
/// Другият продукт в двойка по съвместимост, с толкова данни, колкото стигат
/// за ред в таблица и за плочка на витрината.
/// </summary>
public record CompatibleProductItem(
    Guid Id,
    string Name,
    string Slug,
    string Kind,
    string Status,
    string? BrandName,
    Guid? MainImageMediaAssetId,
    string? ThumbUrl,
    decimal? MinPrice,
    int SortOrder);

/// <summary>
/// Двете посоки на четене от една таблица (Р44).
///
/// `FitsOn` са инструментите, на които този продукт пасва — „подходящо за“ на
/// страницата на консуматива. `Consumables` е обратното четене: консумативите
/// и аксесоарите, които пасват на този продукт — „съвместими консумативи“ на
/// страницата на инструмента.
///
/// И двете се редактират от този екран. Редакторът попълва съвместимостта
/// веднъж, от страницата, на която е — иначе патрончетата се закачат само от
/// страницата на патрончето, а той е на страницата на писалката.
/// </summary>
public record ProductCompatibilityResult(
    IReadOnlyList<CompatibleProductItem> FitsOn,
    IReadOnlyList<CompatibleProductItem> Consumables);

/// <summary>
/// Двата списъка наведнъж, всеки подреден. Редът на ид-тата е редът на показване.
/// </summary>
public record ProductCompatibilityRequest(
    IReadOnlyList<Guid> FitsOn,
    IReadOnlyList<Guid> Consumables);

// --- Свързани продукти ----------------------------------------------------

/// <summary>
/// „От по-висок клас“ и „Допълващи продукти“ (Р212), всеки в своя ред. Елементът е
/// същият като при съвместимостта: редът в панела е един и същ.
/// </summary>
public record ProductLinksResult(
    IReadOnlyList<CompatibleProductItem> Upsells,
    IReadOnlyList<CompatibleProductItem> Complements);

/// <summary>Двата списъка наведнъж. Редът на ид-тата е редът на показване.</summary>
public record ProductLinksRequest(
    IReadOnlyList<Guid> Upsells,
    IReadOnlyList<Guid> Complements);

// --- Вариации (групи от самостоятелни продукти, Р221) ----------------------

/// <summary>
/// Членовете на групата вариации на продукта, по общия ред, ВКЛЮЧИТЕЛНО
/// самия продукт — редицата на страницата го съдържа и табът го показва с
/// „(този продукт)“. Продукт без група връща списък само със себе си.
/// Елементът е същият като при съвместимостта: един ред в таблица на панела.
/// </summary>
public record ProductVariationsResult(IReadOnlyList<CompatibleProductItem> Members);

/// <summary>
/// Целият списък членове наведнъж, включително самия продукт; редът на
/// ид-тата е редът на кръгчетата. Семантиката: „групата на продукта вече се
/// състои точно от тези продукти, в този ред“. Списък само от самия продукт
/// значи „напусни групата“.
/// </summary>
public record ProductVariationsRequest(IReadOnlyList<Guid> MemberIds);
