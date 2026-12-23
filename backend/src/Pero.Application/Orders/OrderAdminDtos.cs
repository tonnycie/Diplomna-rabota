namespace Pero.Application.Orders;

/// <param name="Tarsene">Номер, имейл, име или телефон — четирите полета наведнъж.</param>
/// <param name="Status">Едно от `OrderStatus`; празно значи всички.</param>
/// <param name="PaymentState">Едно от `PaymentStatus`; празно значи всички.</param>
/// <param name="ShippingCode">Методът на доставка, по код.</param>
/// <param name="Ot">Начало на периода по дата на поръчката (включително).</param>
/// <param name="Do">Край на периода (включително — денят се брои цял).</param>
public record OrderAdminFilters(
    string? Tarsene,
    string? Status,
    string? PaymentState,
    string? ShippingCode,
    DateOnly? Ot,
    DateOnly? Do,
    int Page,
    int PageSize);

/// <param name="Items">Броят РЕДОВЕ, не бройките — колоната в списъка е „позиции“.</param>
public record OrderAdminRow(
    Guid Id,
    string Number,
    DateTimeOffset CreatedAt,
    string CustomerName,
    string Email,
    string Phone,
    string Status,
    string PaymentState,
    string ShippingName,
    string PaymentName,
    decimal Total,
    int Items,
    string? TrackingNumber);

public record OrderAdminPage(
    IReadOnlyList<OrderAdminRow> Items,
    int Total,
    int Page,
    int PageSize);

/// <param name="Vazmozhni">
/// Накъде може да тръгне поръчката ОТ СЕГАШНОТО си състояние. Панелът рисува
/// точно този списък като бутони, вместо да държи свой препис на таблицата:
/// два преписа се разминават, а разминаването тук значи бутон, който връща
/// грешка.
/// </param>
public record OrderAdminDetail(
    OrderAdminRow Red,
    IReadOnlyList<OrderAdminItem> Redove,
    OrderAdminSumi Sumi,
    OrderAdminKlient Klient,
    OrderAdminDostavka Dostavka,
    OrderAdminPlashtane Plashtane,
    IReadOnlyList<OrderStatusEntry> Istoriya,
    IReadOnlyList<OrderNoteView> Belezhki,
    IReadOnlyList<OrderStockEntry> Dvizheniya,
    IReadOnlyList<string> Vazmozhni,
    string? InvoiceNumber);

public record OrderAdminItem(
    Guid Id,
    Guid? ProductVariantId,
    string ProductName,
    string? VariantLabel,
    string? Sku,
    string? ProductSlug,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal,
    string? EngravingText,
    decimal? EngravingPrice);

public record OrderAdminSumi(
    decimal Subtotal,
    decimal Discount,
    decimal ShippingCost,
    decimal Total,
    decimal NetAmount,
    decimal TaxAmount,
    decimal VatRate,
    string? CouponCode);

public record OrderAdminKlient(
    Guid? UserId,
    string CustomerName,
    string Email,
    string Phone,
    bool WantsInvoice,
    string? CompanyName,
    string? VatNumber,
    string? CompanyDetails);

/// <param name="TrackingUrl">
/// Сглобена от шаблона в настройките (Р154). Празна, когато шаблон няма — тогава
/// екранът показва само номера.
/// </param>
public record OrderAdminDostavka(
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
    string? TrackingNumber,
    string? TrackingUrl,
    DateTimeOffset? ShippedAt,
    DateTimeOffset? DeliveredAt,
    DateTimeOffset? CancelledAt,
    string? CancelReason,
    DateTimeOffset? ReturnedAt);

public record OrderAdminPlashtane(
    string PaymentCode,
    string PaymentName,
    string PaymentState,
    string? PaymentReference);

public record OrderStatusEntry(
    Guid Id,
    string FromStatus,
    string ToStatus,
    string? UserEmail,
    string? Note,
    DateTimeOffset CreatedAt);

public record OrderNoteView(
    Guid Id,
    string Text,
    string? UserEmail,
    DateTimeOffset CreatedAt);

/// <param name="VariantLabel">Етикетът на варианта — кой точно е мръднал.</param>
public record OrderStockEntry(
    Guid Id,
    string Kind,
    int Quantity,
    int StockAfter,
    string? ProductName,
    string? VariantLabel,
    string? Sku,
    DateTimeOffset CreatedAt);

/// <param name="Status">Исканото състояние.</param>
/// <param name="Note">
/// Бележка към смяната. При отказ тя става и `CancelReason` на поръчката:
/// причината за отказ трябва да се вижда на екрана, без да се разлиства
/// историята.
/// </param>
public record ChangeOrderStatusRequest(string Status, string? Note);

public record ChangePaymentStateRequest(string PaymentState, string? Note);

/// <param name="TrackingNumber">Празно значи „махни го“ — куриерът понякога дава нов.</param>
public record SetTrackingRequest(string? TrackingNumber, string? Carrier);

public record AddOrderNoteRequest(string Text);
