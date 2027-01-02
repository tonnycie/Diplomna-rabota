using Pero.Domain.Common;

namespace Pero.Domain.Shipping;

/// <summary>
/// Клас за доставка (Р318): група продукти с обща надбавка към цената на
/// доставката — „Чупливо“, „Обемно“.
///
/// Надбавката е на класа, не на продукта: собственикът мисли „чупливите стоки
/// струват 1,50 € повече за пренасяне“, а не по една цена на всяка чаша. Една
/// промяна на класа сменя всички продукти в него.
/// </summary>
public class ShippingClass : BaseEntity, IAuditable
{
    public const string AuditType = "shipping_class";

    public string Name { get; set; } = string.Empty;

    /// <summary>За кого е класът — вижда го само панелът.</summary>
    public string? Description { get; set; }

    /// <summary>Надбавката в евро, с ДДС, както цените на методите. Нулата е позволена.</summary>
    public decimal Surcharge { get; set; }

    public int SortOrder { get; set; }

    public string AuditEntityType => AuditType;
}

/// <summary>
/// Таваните на класа — на едно място за валидатора, колоните и тестовете
/// (както `ShippingLimits`).
/// </summary>
public static class ShippingClassLimits
{
    public const int ImeMaks = 60;
    public const int OpisanieMaks = 200;
    public const decimal NadbavkaMaks = 999.99m;
    public const int PodredbaMaks = 9999;
}
