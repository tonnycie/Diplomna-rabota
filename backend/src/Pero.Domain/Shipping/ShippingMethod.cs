using Pero.Domain.Common;

namespace Pero.Domain.Shipping;

/// <summary>
/// Метод на доставка (решение Р106).
///
/// В ТАБЛИЦА, не в настройки: методът има цена, срок, праг, ред и състояние —
/// това е запис, не двойка ключ–стойност. Настройка би значела JSON в колона,
/// тоест данни без схема точно там, където търговецът пипа най-често.
/// </summary>
public class ShippingMethod : BaseEntity, IAuditable
{
    public const string AuditType = "shipping_method";

    /// <summary>
    /// Кодът, по който ПРАВИЛАТА познават метода (`office`, `address`,
    /// `locker`). Ид-то се мени при пресъздаване на реда, кодът — не, затова
    /// `PaymentCompatibility` се допитва до него.
    /// </summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>Редът под името: „избираш го от картата на куриера“, „куриерът звъни преди това“.</summary>
    public string? Description { get; set; }

    public decimal Price { get; set; }

    /// <summary>
    /// Свой праг за безплатна доставка. **Null значи „ползвай общия“**
    /// (`Shop.FreeShippingThreshold`), а **нула значи „винаги безплатна“** —
    /// две различни неща, и затова полето е nullable.
    /// </summary>
    public decimal? FreeOver { get; set; }

    /// <summary>Срок в РАБОТНИ дни, най-малко.</summary>
    public int LeadTimeDaysMin { get; set; }

    /// <summary>
    /// Срок в работни дни, най-много. Равен на минимума значи точен срок
    /// („в сряда, 4 ноември“); по-голям дава диапазон („4–5 ноември“).
    /// </summary>
    public int LeadTimeDaysMax { get; set; }

    /// <summary>Иска ли избран офис, за да стане поръчката.</summary>
    public bool RequiresOffice { get; set; }

    /// <summary>„Еконт“, „Спиди“ или празно за собствена доставка.</summary>
    public string? Carrier { get; set; }

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }

    /// <summary>
    /// Колко плаща магазинът на куриера за една пратка с този метод, без ДДС —
    /// по избор. Преписва се в поръчката за „Печалба“ (Р325); вижда се само с
    /// политика `Orders` (Р330) и не влиза в дневника.
    /// </summary>
    public decimal? CourierCost { get; set; }

    public string AuditEntityType => AuditType;
}
