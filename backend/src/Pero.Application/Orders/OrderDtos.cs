namespace Pero.Application.Orders;

/// <summary>
/// Заявката за поръчка — всичко, което checkout екранът събира.
/// </summary>
/// <param name="IdempotencyKey">
/// Ключ, измислен от клиента ВЕДНЪЖ за този екран (Р137). Втора заявка със
/// същия ключ връща същата поръчка, вместо да създаде нова. Блокираният бутон
/// спира второто щракане, но не спира презареждане, прекъсната мрежа или
/// натиснат „назад“.
/// </param>
/// <param name="ExpectedTotal">
/// Сумата, която клиентът ВИЖДА на екрана. Сървърът я сверява със своята и
/// отказва при разминаване (Р96 продължава): поръчка, минала тихо по стара
/// цена, е най-скъпият възможен дефект.
/// </param>
public record CreateOrderRequest(
    string IdempotencyKey,
    string Email,
    string Phone,
    string CustomerName,
    string ShippingCode,
    Guid? CourierOfficeId,
    string? City,
    string? Street,
    string? PostalCode,
    string? Note,
    string PaymentCode,
    string? CouponCode,
    bool WantsInvoice,
    string? CompanyName,
    string? VatNumber,
    string? CompanyDetails,
    bool AcceptedTerms,
    decimal ExpectedTotal);

/// <param name="Field">Кое поле е виновно; празно за грешка извън поле.</param>
public record OrderIssue(string Field, string Code, string Message);

/// <param name="Token">
/// Токенът за четене на поръчката (Р141). Връща се ВЕДНЪЖ, при създаването:
/// витрината го слага в адреса на „Готово“. Номерът е предсказуем, значи без
/// токен всеки би чел чужда поръчка, като брои.
/// </param>
public record OrderCreated(
    Guid Id,
    string Number,
    string Token,
    string Status,
    string PaymentState,
    decimal Total,
    string? PaymentMessage);

public record OrderItemView(
    Guid Id,
    Guid? ProductId,
    Guid? ProductVariantId,
    string ProductName,
    string? ProductSlug,
    string? VariantLabel,
    string? Sku,
    Guid? ImageMediaAssetId,
    int Quantity,
    decimal UnitPrice,
    decimal UnitPriceLeva,
    decimal LineTotal,
    decimal LineTotalLeva,
    string? EngravingText);

/// <summary>
/// Поръчката, както клиентът я вижда на „Готово“ и в „Моите поръчки“.
///
/// Носи и двойното обозначаване (Р48, потвърдено с Р139): макетът показва само
/// евро, защото е писан за период след 08.08.2026, но витрината показва лева
/// навсякъде другаде. Магазин с лева в количката и само евро на плащането
/// изглежда сякаш крие нещо.
/// </summary>
public record OrderView(
    Guid Id,
    string Number,
    string Status,
    string PaymentState,
    DateTime CreatedAt,
    string Email,
    string Phone,
    string CustomerName,
    string ShippingCode,
    string ShippingName,
    string? Carrier,
    string? OfficeLabel,
    string? City,
    string? Street,
    string? PostalCode,
    string? Note,
    DateOnly DeliveryFrom,
    DateOnly DeliveryTo,
    string PaymentCode,
    string PaymentName,
    decimal Subtotal,
    decimal SubtotalLeva,
    decimal Discount,
    decimal ShippingCost,
    decimal Total,
    decimal TotalLeva,
    decimal NetAmount,
    decimal TaxAmount,
    decimal VatRate,
    string? CouponCode,
    bool WantsInvoice,
    string? CompanyName,
    string? VatNumber,
    string? CompanyDetails,
    IReadOnlyList<OrderItemView> Items);

/// <summary>Ред от „Моите поръчки“ — малко полета, защото списъкът се скролва.</summary>
public record OrderSummary(
    Guid Id,
    string Number,
    string Status,
    string PaymentState,
    DateTime CreatedAt,
    decimal Total,
    decimal TotalLeva,
    int ItemCount,
    string ShippingName);

/// <summary>
/// Какво прави купонът с ТАЗИ количка — преглед, без нищо да се записва.
/// </summary>
/// <param name="Applies">Важи ли купонът сега.</param>
/// <param name="ErrorCode">Машинният код на отказа; празен при успех.</param>
/// <param name="ThresholdLost">
/// Отстъпката ли събаря поръчката под прага за безплатна доставка (Р132).
/// Екранът го КАЗВА, преди клиентът да натисне: иначе доставката поскъпва
/// между две натискания и това се чете като измама.
/// </param>
public record CouponPreview(
    bool Applies,
    string Code,
    decimal Discount,
    decimal DiscountLeva,
    decimal Subtotal,
    decimal ShippingCost,
    decimal Total,
    decimal TotalLeva,
    bool ThresholdLost,
    string ErrorCode,
    string Message);

public record ApplyCouponRequest(string Code, string ShippingCode);
