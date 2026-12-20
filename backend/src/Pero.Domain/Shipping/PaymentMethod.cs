using Pero.Domain.Common;

namespace Pero.Domain.Shipping;

/// <summary>
/// Начин на плащане.
///
/// Симетрично на <see cref="ShippingMethod"/> и по същата причина: търговецът
/// включва и изключва, пише текста, който клиентът вижда, и мести реда.
/// </summary>
public class PaymentMethod : BaseEntity, IAuditable
{
    public const string AuditType = "payment_method";

    /// <summary>`cod`, `bank` или `card` — вж. <see cref="PaymentCodes"/>.</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Текстът под името. При банковия превод тук стои обещанието, че данните
    /// идват с писмото — Р118: поръчката се приема веднага, но тръгва след
    /// постъпване на сумата, и това трябва да е казано ПРЕДИ натискането.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Надценка. **Нула за всички** (Р119): макетът обещава „без такси след
    /// този екран“. Полето съществува, защото утре може да се наложи, но
    /// докато е нула, обещанието е вярно.
    /// </summary>
    public decimal Surcharge { get; set; }

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }

    public string AuditEntityType => AuditType;
}
