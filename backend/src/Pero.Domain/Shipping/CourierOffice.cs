using Pero.Domain.Common;

namespace Pero.Domain.Shipping;

/// <summary>
/// Офис или автомат на куриер (решение Р107).
///
/// ЛОКАЛНА таблица, не чуждо API. Еконт и Спиди искат договор и живи ключове;
/// дипломна работа, чиято демонстрация зависи от чужд сървър, се проваля в
/// деня на защитата. Таблицата е устроена така, че синхронизация да влезе с
/// една фонова задача: `ExternalId` пази техния идентификатор, за да може
/// следващо изтегляне да обнови реда, вместо да го дублира.
///
/// <see cref="OpeningHours"/> е най-важното поле на целия запис. Checkout
/// макетът го казва направо: работното време е ИСТИНСКАТА причина за избора на
/// офис и се вижда ПРЕДИ него.
/// </summary>
public class CourierOffice : BaseEntity
{
    /// <summary>„Еконт“ или „Спиди“.</summary>
    public string Carrier { get; set; } = string.Empty;

    /// <summary>Идентификаторът на офиса у куриера — за бъдеща синхронизация.</summary>
    public string? ExternalId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string City { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    /// <summary>„08:30–18:30, събота до 13:00“ или „24/7“ при автомат.</summary>
    public string OpeningHours { get; set; } = string.Empty;

    public bool IsAutomat { get; set; }

    /// <summary>
    /// Координатите. Не се показват на карта (Р116 — картата иска чужда услуга
    /// и ключ), но подреждат резултатите по близост до центъра на града.
    /// </summary>
    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    public bool IsActive { get; set; } = true;
}
