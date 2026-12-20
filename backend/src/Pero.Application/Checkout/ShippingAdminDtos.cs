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
    int SortOrder);

public record ShippingMethodInput(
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
    int SortOrder);

public record PaymentMethodView(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    decimal Surcharge,
    bool IsActive,
    int SortOrder);

public record PaymentMethodInput(
    string Code,
    string Name,
    string? Description,
    decimal Surcharge,
    bool IsActive,
    int SortOrder);
