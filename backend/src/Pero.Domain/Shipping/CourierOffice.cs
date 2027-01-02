using Pero.Domain.Common;

namespace Pero.Domain.Shipping;

/// <summary>
/// Офис или автомат на куриер от РЕЗЕРВНИЯ списък (решения Р107, Р314).
///
/// Клиентът избира офиса от картата на самия куриер (`<iframe>` в чекаута,
/// Р314); избраното отива в поръчката като стойности и тук НЕ влиза (Р316) —
/// иначе всеки посетител би писал в общата таблица. Тази ЛОКАЛНА таблица остава
/// за „Избери от списъка“: показването на дипломната работа не бива да зависи
/// от чужд сървър. API на куриер не се вика — то иска договор и живи ключове.
/// `ExternalId` пази идентификатора у куриера, ако някога влезе синхронизация.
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
    /// Координатите. Резервният списък не е карта — картата е на куриера (Р314,
    /// сменя Р116); подреждат резултатите по близост до центъра на града.
    /// </summary>
    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    public bool IsActive { get; set; } = true;
}
