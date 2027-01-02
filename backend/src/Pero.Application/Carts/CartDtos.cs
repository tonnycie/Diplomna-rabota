namespace Pero.Application.Carts;

/// <summary>
/// Защо ред в количката не може да се купи такъв, какъвто е.
///
/// Предупреждението НЕ е отказ: редът се показва, човекът вижда какво се е
/// случило и го поправя сам. Мълчаливата поправка е по-лоша — количка, която
/// сама смъква количеството, кара човека да се чуди дали е сбъркал.
/// </summary>
public enum CartLineWarning
{
    /// <summary>Всичко е наред.</summary>
    Nyama,

    /// <summary>Наличността е паднала под поръчаното количество.</summary>
    NedostatachnaNalichnost,

    /// <summary>Вариантът е изчерпан.</summary>
    Izcherpan,

    /// <summary>Продуктът е скрит или свален от продажба (Р104).</summary>
    Nedostapen,

    /// <summary>Цената се е променила, откакто редът е добавен (Р96).</summary>
    PromenenaCena,
}

/// <summary>
/// Ред в количката, както го вижда витрината.
///
/// Името, снимката и цената идват от каталога при всяко четене — количката не
/// ги пази (вж. <c>CartItem</c>). Затова редът тук е по-богат от реда в базата.
/// </summary>
/// <param name="Id">Ид на реда — с него се сменя количеството и се премахва.</param>
/// <param name="ProductSlug">За връзката към продукта.</param>
/// <param name="ImageMediaAssetId">
/// Ид на снимката, не готов адрес — същото като в каталожната карта: адресите
/// се строят от витрината, защото тя знае коя ширина ѝ трябва.
/// </param>
/// <param name="VariantSku">Артикулният номер; null при чернова (Р76).</param>
/// <param name="UnitPrice">Цената на БРОЙКА, с гравирането вътре.</param>
/// <param name="LineTotal">Цена на бройка по количество; нула за недостъпен ред.</param>
/// <param name="PriceAtAdd">Цената при добавяне — само за съобщението (Р96).</param>
/// <param name="Available">Участва ли редът в сумата (Р104).</param>
/// <param name="Stock">
/// Бройките за продажба. Нула без следене (Р207): колко най-много може да се
/// вземе, казва `MaxQuantity`.
/// </param>
/// <param name="Warning">
/// Името на стойността от <see cref="CartLineWarning"/>, като НИЗ — същата
/// конвенция като `ProductKind` в каталожната карта. Число в отговора прави
/// мрежовия дневник нечетим, а вмъкване на стойност в средата на enum-а тихо
/// сменя значението на всичко, което вече е записано у клиента.
/// </param>
/// <param name="MaxQuantity">Таванът на реда, от правилото в `StockAvailability`.</param>
public record CartItemView(
    Guid Id,
    Guid ProductId,
    Guid ProductVariantId,
    string ProductName,
    string ProductSlug,
    string? VariantSku,
    string? VariantLabel,
    Guid? ImageMediaAssetId,
    string? ImageAlt,
    int Quantity,
    decimal UnitPrice,
    decimal UnitPriceLeva,
    decimal LineTotal,
    decimal LineTotalLeva,
    decimal PriceAtAdd,
    string? EngravingText,
    decimal? EngravingPrice,
    int EngravingExtraDays,
    bool Available,
    int Stock,
    string Warning,
    int MaxQuantity);

/// <summary>
/// Състоянието на лентата за безплатна доставка, както витрината го рисува.
///
/// Идва от количката, защото прагът и сумата са тук. Продуктовата страница
/// рисува същата лента от същия обект — така числото е едно (Р101).
/// </summary>
public record FreeShippingView(
    bool Show,
    bool Reached,
    decimal Threshold,
    decimal ThresholdLeva,
    decimal Remaining,
    decimal RemainingLeva,
    decimal Progress);

/// <summary>
/// Цялата количка. Всяка операция връща точно това (Р102): страницата, мини
/// количката и лентата четат един и същ обект, значи няма как да се разминат.
/// </summary>
/// <param name="ItemCount">Сборът на количествата — числото върху иконата.</param>
/// <param name="HasUnavailable">Има ли ред извън сумата, за да се обясни.</param>
/// <param name="MaxEngravingExtraDays">
/// Най-дългата добавка към срока сред редовете. Срокът на доставка е Етап 11,
/// но добавката е свойство на СЪДЪРЖАНИЕТО на количката, не на метода — затова
/// се смята тук и чака кой да я ползва.
/// </param>
/// <param name="Surcharge">
/// Надбавката на класа за доставка, която тази количка носи (Р319) — най-високата
/// сред редовете в сумата; нула без клас. Дали се плаща, решава методът и прагът.
/// </param>
/// <param name="SurchargeName">Името на класа ѝ — за „вкл. 1,50 € за „Чупливо““.</param>
public record CartView(
    IReadOnlyList<CartItemView> Items,
    int ItemCount,
    int LineCount,
    decimal Subtotal,
    decimal SubtotalLeva,
    bool HasUnavailable,
    int MaxEngravingExtraDays,
    FreeShippingView FreeShipping,
    decimal Surcharge = 0m,
    string? SurchargeName = null);

/// <param name="Quantity">От 1 до 99 (CartLimits).</param>
/// <param name="EngravingText">
/// Текст за гравиране или null. Част е от самоличността на реда (Р98): същият
/// вариант с друг текст е ДРУГ ред, не количество две.
/// </param>
public record AddToCartRequest(
    Guid ProductVariantId,
    int Quantity,
    string? EngravingText);

public record UpdateCartItemRequest(int Quantity);
