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

    /// <summary>Офисът като ТЕКСТ: „Еконт „Руски“ — бул. Руски 15“.</summary>
    public string? OfficeLabel { get; set; }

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

    public decimal ShippingCost { get; set; }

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

    // --- Редовете -------------------------------------------------------------------

    public List<OrderItem> Items { get; set; } = [];

    public string AuditEntityType => AuditType;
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
}
