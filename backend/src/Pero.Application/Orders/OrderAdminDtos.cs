namespace Pero.Application.Orders;

/// <param name="Tarsene">Номер, имейл, име или телефон — четирите полета наведнъж.</param>
/// <param name="Status">Едно от `OrderStatus`; празно значи всички.</param>
/// <param name="PaymentState">Едно от `PaymentStatus`; празно значи всички.</param>
/// <param name="ShippingCode">Методът на доставка, по код.</param>
/// <param name="Email">ТОЧЕН имейл — филтърът „Клиент“ (хваща и гости).</param>
/// <param name="Trashed">Истина показва САМО кошчето; лъжа го изключва (Р232).</param>
/// <param name="Ot">Начало на периода по дата на поръчката (включително).</param>
/// <param name="Do">Край на периода (включително — денят се брои цял).</param>
/// <param name="Sort">
/// `createdAt` (подразбиране) или `total`. Невалидна стойност значи
/// подразбирането, не грешка: подредбата е удобство, а не договор.
/// </param>
/// <param name="Desc">Посоката. Подразбирането е най-новите най-отгоре.</param>
public record OrderAdminFilters(
    string? Tarsene,
    string? Status,
    string? PaymentState,
    string? ShippingCode,
    string? Email,
    bool Trashed,
    DateOnly? Ot,
    DateOnly? Do,
    string? Sort,
    bool Desc,
    int Page,
    int PageSize);

/// <summary>Полетата, по които списъкът умее да се подрежда.</summary>
public static class OrderSortFields
{
    public const string CreatedAt = "createdAt";

    public const string Total = "total";
}

/// <param name="Items">Броят РЕДОВЕ, не бройките — колоната в списъка е „позиции“.</param>
/// <param name="CustomerOrdersCount">
/// Броят поръчки на СЪЩИЯ имейл, без „Отказана“ и без кошчето (Р234).
/// Екранът го превръща в категория: „редовен · 7“.
/// </param>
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
    string? TrackingNumber,
    string? City,
    string? Street,
    string? PostalCode,
    string? OfficeLabel,
    int CustomerOrdersCount,
    bool Trashed);

/// <summary>
/// Броячите на табовете (Р232). `All` е всичко БЕЗ кошчето — както при
/// продуктите: „Всички (300)“ трябва да отваря точно триста реда.
/// </summary>
public record OrderAdminCounts(
    int All,
    int New,
    int Accepted,
    int Shipped,
    int Delivered,
    int Cancelled,
    int Returned,
    int Trashed);

/// <summary>Ред от попъпа „Клиент“: DISTINCT по имейл от самите поръчки.</summary>
/// <param name="Orders">По правилото на „Купувал“: без „Отказана“, без кошчето.</param>
public record OrderCustomerRow(string Name, string Email, int Orders);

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
    DateTimeOffset? ReturnedAt,

    // Надбавката на класа, вътре в `ShippingCost` (Р319): „вкл. 1,50 € за
    // „Чупливо““. НАЙ-ОТЗАД, с подразбиране — записът се чете по позиция.
    decimal ShippingSurcharge = 0m,
    string? ShippingClassName = null,

    // Платеното на куриера без ДДС (Р325) — детайлът е с политика `Orders` (Р330).
    decimal? CourierCost = null);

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

// --- Масовите действия (Етап 2) ----------------------------------------------

/// <param name="Ids">От 1 до 200 ид-та — колкото е и най-дългата страница.</param>
public record BulkOrderIdsRequest(IReadOnlyList<Guid> Ids);

/// <param name="Note">
/// ЕДНА причина за всички — масовият отказ я иска веднъж и тя влиза във
/// всяко писмо и всеки ред от историята.
/// </param>
public record BulkOrderStatusRequest(IReadOnlyList<Guid> Ids, string Status, string? Note);

/// <param name="Number">Номерът, за да се изпише „№…, причина“ без второ четене.</param>
/// <param name="Reason">ЧОВЕШКАТА причина — от `OrderWorkflow`/`Prichina`.</param>
public record BulkOrderSkipped(Guid Id, string Number, string Reason);

/// <summary>
/// Частичният резултат на масово действие: винаги 200 при валидна заявка,
/// а отделните откази са в `Skipped` с причина. Смесен пакет, който пада
/// целият заради една поръчка, кара човека да отмята наново по една.
/// </summary>
public record BulkOrderResult(
    IReadOnlyList<Guid> Succeeded,
    IReadOnlyList<BulkOrderSkipped> Skipped);

public record ChangePaymentStateRequest(string PaymentState, string? Note);

/// <param name="TrackingNumber">Празно значи „махни го“ — куриерът понякога дава нов.</param>
public record SetTrackingRequest(string? TrackingNumber, string? Carrier);

/// <param name="CourierCost">От 0 до 999,99 €, без ДДС; празното го чисти.</param>
public record SetCourierCostRequest(decimal? CourierCost);

public record AddOrderNoteRequest(string Text);
