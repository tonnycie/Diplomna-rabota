using Pero.Domain.Common;

namespace Pero.Domain.Orders;

/// <summary>
/// Поръчката (решение Р122).
///
/// **Снимка, не връзка.** Всичко, което клиентът е видял на екрана, се пази
/// тук като СТОЙНОСТИ: имената на методите, адресът, цените, ставката на ДДС.
/// Продукт, преименуван след поръчката, метод, изтрит от настройките, или
/// адрес, изтрит от клиента, не бива да променят документ, който вече е
/// изпратен по пощата.
///
/// Връзки към варианта и към методите все пак има — но само за отчети
/// (Етап 14). Нито едно показване на поръчката не минава през тях.
///
/// Това е третото място в проекта, където се прилага същото правило:
/// `AuditLogs` пази имейла на извършителя (Етап 1), `ProductPriceHistory`
/// пази цената (Етап 5), а тук се пази цялата сделка.
/// </summary>
public class Order : BaseEntity, IAuditable
{
    public const string AuditType = "order";

    /// <summary>`PERO-2026-000123` (Р123). Уникален.</summary>
    public string Number { get; set; } = string.Empty;

    /// <summary>Докъде е стигнала СТОКАТА. Низ, не число (като `ProductStatus`).</summary>
    public string Status { get; set; } = OrderStatus.Nova;

    /// <summary>Докъде са стигнали ПАРИТЕ. Отделно поле (Р129).</summary>
    public string PaymentState { get; set; } = PaymentStatus.Chaka;

    // --- Купувачът -----------------------------------------------------------

    /// <summary>
    /// Профилът, ако поръчката е от влязъл клиент. **Nullable** (Р127): гостът
    /// поръчва без профил, а поръчката му пази имейла, не потребителя.
    /// </summary>
    public Guid? UserId { get; set; }

    public string Email { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    /// <summary>Име и фамилия в ЕДНО поле — куриерската разписка ги изписва слято.</summary>
    public string CustomerName { get; set; } = string.Empty;

    /// <summary>
    /// Токенът, с който гост чете поръчката си (Р141). Номерът е предсказуем;
    /// без токен всеки би чел чужда поръчка, като брои.
    /// </summary>
    public string AccessToken { get; set; } = string.Empty;

    // --- Доставка (като стойности) --------------------------------------------

    public Guid? ShippingMethodId { get; set; }

    public string ShippingCode { get; set; } = string.Empty;

    /// <summary>Името, както е било В МОМЕНТА на поръчката.</summary>
    public string ShippingName { get; set; } = string.Empty;

    public string? Carrier { get; set; }

    /// <summary>Избраният офис, когато методът иска такъв.</summary>
    public Guid? CourierOfficeId { get; set; }

    /// <summary>
    /// Офисът като ТЕКСТ: „Еконт „Руски“ — бул. Руски 15“, а от картата на
    /// куриера — „Спиди ПЛОВДИВ - МАРИЯ ЛУИЗА (867) — ул. Гео Милев No 10“ (Р316).
    /// </summary>
    public string? OfficeLabel { get; set; }

    /// <summary>
    /// Номерът на офиса у куриера, когато е избран от картата (Р316). По него
    /// гишето намира пратката; локалният офис е в `CourierOfficeId`.
    /// </summary>
    public string? OfficeCode { get; set; }

    public string? City { get; set; }

    public string? Street { get; set; }

    public string? PostalCode { get; set; }

    /// <summary>Бележка за куриера или за магазина. Сгъната на екрана.</summary>
    public string? Note { get; set; }

    /// <summary>Обещаният срок, като КОНКРЕТНИ дати (Р108, Етап 11).</summary>
    public DateOnly DeliveryFrom { get; set; }

    public DateOnly DeliveryTo { get; set; }

    // --- Плащане ---------------------------------------------------------------

    public Guid? PaymentMethodId { get; set; }

    public string PaymentCode { get; set; } = string.Empty;

    public string PaymentName { get; set; } = string.Empty;

    /// <summary>Референцията от доставчика на плащане. При офлайн — номерът.</summary>
    public string? PaymentReference { get; set; }

    // --- Сумите ----------------------------------------------------------------

    public decimal Subtotal { get; set; }

    public decimal Discount { get; set; }

    /// <summary>Доставката с надбавката на класа вътре — фактурата и справките не я делят.</summary>
    public decimal ShippingCost { get; set; }

    /// <summary>
    /// Надбавката на класа, реално платена (Р319, Р320): нула при безплатна
    /// доставка. Вътре е в `ShippingCost`; пази се за реда „вкл. 1,50 € за
    /// „Чупливо““.
    /// </summary>
    public decimal ShippingSurcharge { get; set; }

    /// <summary>Името на класа, чиято надбавка е платена — като стойност (Р122).</summary>
    public string? ShippingClassName { get; set; }

    /// <summary>
    /// Платеното на куриера, без ДДС (Р325): преписва се от метода при поръчката и
    /// се сменя от детайла, защото върната пратка струва повече. Само с политика
    /// `Orders` (Р330), не влиза в дневника.
    /// </summary>
    public decimal? CourierCost { get; set; }

    public decimal Total { get; set; }

    /// <summary>Данъчната основа — общото без ДДС.</summary>
    public decimal NetAmount { get; set; }

    public decimal TaxAmount { get; set; }

    /// <summary>
    /// Ставката, с която е смятано. Пази се, защото ставката е настройка и се
    /// мени: фактура отпреди година трябва да казва данъка от онзи ден.
    /// </summary>
    public decimal VatRate { get; set; }

    // --- Купон ------------------------------------------------------------------

    public Guid? CouponId { get; set; }

    /// <summary>Кодът като текст — купонът може да бъде изтрит.</summary>
    public string? CouponCode { get; set; }

    // --- Фактура -----------------------------------------------------------------

    public bool WantsInvoice { get; set; }

    public string? CompanyName { get; set; }

    public string? VatNumber { get; set; }

    /// <summary>МОЛ и адрес по регистрация — едно поле, както на екрана.</summary>
    public string? CompanyDetails { get; set; }

    // --- Обработка (Етап 13) ---------------------------------------------------

    /// <summary>
    /// Номерът на товарителницата. Единственото проследяване, което магазинът
    /// може да даде (Р107, Р154): връзката се СГЛОБЯВА от шаблон в
    /// настройките, не се вика API на куриера.
    /// </summary>
    public string? TrackingNumber { get; set; }

    /// <summary>
    /// Четирите дати на обработката се пазят като отделни колони, а не се
    /// четат от `OrderStatusHistory`.
    ///
    /// Историята е пълната истина и тя остава; но „кои поръчки са изпратени
    /// миналата седмица“ през нея е заявка с подзаявка на всеки ред, а това са
    /// въпросите на таблото в Етап 14. Същото правило като `StockAfter` в
    /// книгата на движенията: изчислимото се пази, когато се чете често.
    /// </summary>
    public DateTimeOffset? ShippedAt { get; set; }

    public DateTimeOffset? DeliveredAt { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }

    /// <summary>Защо е отказана — думите на този, който я е отказал.</summary>
    public string? CancelReason { get; set; }

    public DateTimeOffset? ReturnedAt { get; set; }

    /// <summary>
    /// Кога поръчката е преместена в кошчето (Р232). `null` значи „не е“.
    ///
    /// Кошчето е СКРИВАНЕ, не триене: поръчката е документ — склад,
    /// номерация, история — и изчезването ѝ би направило книгата на склада
    /// неразказваема. Преместването не пипа статуса, склада и не праща писмо;
    /// окончателно триене няма.
    /// </summary>
    public DateTimeOffset? TrashedAt { get; set; }

    // --- Редовете -------------------------------------------------------------------

    public List<OrderItem> Items { get; set; } = [];

    public List<OrderStatusChange> StatusHistory { get; set; } = [];

    public List<OrderNote> Notes { get; set; } = [];

    public string AuditEntityType => AuditType;
}

/// <summary>
/// Един ред от дневника на състоянията — append-only, като книгата на склада.
///
/// Дневникът на промените (`AuditLogs`, Етап 1) също пази смените, но той е
/// техническият запис: един ред на запис, с JSON вътре. Тук редът е част от
/// поръчката и се показва на екрана ѝ като разказ — „приета в 10:14 от Иван,
/// изпратена в 16:02“. Два записа на едно събитие, но с различни читатели.
/// </summary>
public class OrderStatusChange
{
    public Guid Id { get; set; }

    public Guid OrderId { get; set; }

    public Order? Order { get; set; }

    /// <summary>Състоянието ПРЕДИ смяната. Празно само при раждането.</summary>
    public string FromStatus { get; set; } = string.Empty;

    public string ToStatus { get; set; } = string.Empty;

    /// <summary>
    /// Кой я е направил. Nullable: отмяната от клиента и бъдещите автоматични
    /// смени нямат служител зад себе си.
    /// </summary>
    public Guid? UserId { get; set; }

    /// <summary>Имейлът като ТЕКСТ — по правилото на `AuditLogs`: човекът може да си отиде.</summary>
    public string? UserEmail { get; set; }

    /// <summary>Бележката към самата смяна — причината за отказ например.</summary>
    public string? Note { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// Вътрешна бележка по поръчката. Append-only и НЕВИДИМА за клиента.
///
/// Не се редактира и не се трие нарочно: бележка, която може да бъде сменена,
/// не върши работата на бележка — „клиентът се обади, че ще я вземе в събота“
/// трябва да остане казано в деня, в който е казано.
/// </summary>
public class OrderNote
{
    public Guid Id { get; set; }

    public Guid OrderId { get; set; }

    public Order? Order { get; set; }

    public string Text { get; set; } = string.Empty;

    public Guid? UserId { get; set; }

    public string? UserEmail { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// Ред от поръчката — снимка на онова, което е купено.
///
/// Името, артикулният номер и цената се ПРЕПИСВАТ при създаването. Връзката
/// към варианта остава за отчетите (кой продукт колко се продава), но нито
/// едно показване на поръчката не минава през нея: вариант, изтрит от
/// каталога, не бива да изпразни ред от документ.
/// </summary>
public class OrderItem : BaseEntity
{
    public Guid OrderId { get; set; }

    public Order? Order { get; set; }

    /// <summary>Само за отчети. Nullable: вариантът може да бъде изтрит.</summary>
    public Guid? ProductVariantId { get; set; }

    public Guid? ProductId { get; set; }

    public string ProductName { get; set; } = string.Empty;

    /// <summary>„Тъмносиньо · M“ — съчетанието по оси, както клиентът го е видял.</summary>
    public string? VariantLabel { get; set; }

    public string? Sku { get; set; }

    /// <summary>Адресът на продукта в деня на поръчката — за връзка от писмото.</summary>
    public string? ProductSlug { get; set; }

    /// <summary>
    /// Снимката, която клиентът е видял.
    ///
    /// Преписва се заедно с името по същата причина (Р122): резюмето на
    /// поръчката и писмото трябва да показват онова, което е било купено, а не
    /// новата снимка, качена месец по-късно. Nullable, защото продукт без
    /// снимка е възможен.
    /// </summary>
    public Guid? ImageMediaAssetId { get; set; }

    public int Quantity { get; set; }

    /// <summary>Цената за БРОЙКА, с включено ДДС.</summary>
    public decimal UnitPrice { get; set; }

    /// <summary>Цена × количество. Пази се, за да не се смята наново при четене.</summary>
    public decimal LineTotal { get; set; }

    /// <summary>Текстът за гравиране — част от самоличността на реда (Р98).</summary>
    public string? EngravingText { get; set; }

    public decimal? EngravingPrice { get; set; }

    /// <summary>
    /// Ставката на реда. Днес е една за целия магазин (Р111), но се пази на
    /// реда, защото утре може да стане различна по продукт — а фактурата от
    /// онзи ден трябва да остане вярна.
    /// </summary>
    public decimal VatRate { get; set; }

    /// <summary>
    /// Доставната цена за брой в деня на продажбата (Р327), без ДДС. Преписва се,
    /// за да не сменя по-късна доставка стара печалба; празно — не е била известна.
    /// </summary>
    public decimal? UnitCost { get; set; }
}
