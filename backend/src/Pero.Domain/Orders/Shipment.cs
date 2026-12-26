using Pero.Domain.Common;

namespace Pero.Domain.Orders;

/// <summary>
/// Една пратка към поръчка (решение Р181).
///
/// Отделна таблица, а не колони в `Orders`, защото поръчката има нула, една
/// или повече пратки: стоката може да тръгне в два пакета или да се върне с
/// нова товарителница.
///
/// Засега никой не я пълни. `Orders.TrackingNumber` остава мястото на номера,
/// който се въвежда на ръка (Р154), и ще се премести тук със задачата за
/// товарителницата. Дотогава празната таблица е очаквана.
/// </summary>
public class Shipment : BaseEntity, IAuditable
{
    public const string AuditType = "shipment";

    public Guid OrderId { get; set; }

    /// <summary>Едно от <see cref="ShipmentDirection"/>.</summary>
    public string Direction { get; set; } = ShipmentDirection.KamKlienta;

    /// <summary>Едно от <see cref="ShipmentStatus"/>.</summary>
    public string Status { get; set; } = ShipmentStatus.Sazdadena;

    /// <summary>Куриерът. Празно при собствена доставка, както в `Orders`.</summary>
    public string? Carrier { get; set; }

    /// <summary>Празно, докато куриерът не го е дал.</summary>
    public string? TrackingNumber { get; set; }

    public DateTimeOffset? ShippedAt { get; set; }

    public DateTimeOffset? DeliveredAt { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }

    public string AuditEntityType => AuditType;
}
