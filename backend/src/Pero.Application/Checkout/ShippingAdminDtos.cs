namespace Pero.Application.Checkout;

/// <param name="FreeOver">
/// Свой праг. **Null значи „ползвай общия“**, а **нула значи „винаги
/// безплатна“** — две различни неща, и екранът трябва да ги различава.
/// </param>
public record ShippingMethodView(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string? Carrier,
    decimal Price,
    decimal? FreeOver,
    int LeadTimeDaysMin,
    int LeadTimeDaysMax,
    bool RequiresOffice,
    bool IsActive,
    int SortOrder,

    // Колко плаща магазинът на куриера за пратка, без ДДС (Р325) — по избор.
    // Методите са с политика `Admin`, затова числото не излиза извън `Orders`
    // (Р330). НАЙ-ОТЗАД, с подразбиране.
    decimal? CourierCost = null);

/// <param name="Price">
/// Nullable, за да се различи ЛИПСВАЩОТО от нулата (Р239): липсващо поле в
/// JSON иначе пристига като 0 и прави доставката безплатна за всички, с
/// отговор „успех“. Липсата е грешка до полето; нулата е „безплатна“.
/// </param>
/// <param name="LeadTimeDaysMin">По същата причина: липсата не е „същия ден“.</param>
public record ShippingMethodInput(
    string Code,
    string Name,
    string? Description,
    string? Carrier,
    decimal? Price,
    decimal? FreeOver,
    int? LeadTimeDaysMin,
    int? LeadTimeDaysMax,
    bool RequiresOffice,
    bool IsActive,
    int SortOrder,
    decimal? CourierCost = null);

public record PaymentMethodView(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    decimal Surcharge,
    bool IsActive,
    int SortOrder);

/// <param name="Surcharge">
/// Липсващата надценка е нула, а всяка друга стойност е отказ (Р119, Р245):
/// панелът вече не праща полето, а договорът го пази за деня, в който
/// надценка се въведе и влезе в сметката.
/// </param>
public record PaymentMethodInput(
    string Code,
    string Name,
    string? Description,
    decimal? Surcharge,
    bool IsActive,
    int SortOrder);
