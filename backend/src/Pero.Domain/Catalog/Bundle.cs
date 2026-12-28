using Pero.Domain.Common;

namespace Pero.Domain.Catalog;

/// <summary>
/// „Често купувани заедно“ — бъндъл (Р218).
///
/// Бъндълът е ГЛОБАЛЕН: прави се веднъж в мениджъра и се закача към много
/// продукти. Същата група „писалка + пълнител + мастило“ върви с всяка
/// писалка от серията — по бъндъл на продукт собственикът би поправял една
/// и съща отстъпка на десет места и девет от тях биха изостанали.
///
/// Двете намаления са ЦЕЛИ проценти 0–100 върху РЕДОВНАТА цена и по смисъл
/// важат само при покупка на целия бъндъл. Тази задача само ги пази вярно;
/// магазинът ще ги прилага в отделна задача, затова тук няма никаква сметка.
/// </summary>
public class Bundle : BaseEntity, IAuditable
{
    public const string AuditType = "bundle";

    public string Title { get; set; } = string.Empty;

    /// <summary>Чернова или публикуван (<see cref="BundleStatus"/>), без кошче.</summary>
    public string Status { get; set; } = BundleStatus.Draft;

    /// <summary>
    /// Намалението на ОСНОВНИЯ продукт — онзи, към чиято страница е закачен
    /// бъндълът, не ред от състава. Нула значи без намаление.
    /// </summary>
    public int PrimaryDiscountPercent { get; set; }

    /// <summary>
    /// Клиентът ще може да маха отметки от продуктите, а цената ще се
    /// преизчислява. Тук е само флагът: показването идва със следваща задача.
    /// </summary>
    public bool AllowCustomize { get; set; } = true;

    /// <summary>Отметките по подразбиране: чекнати или нечекнати.</summary>
    public bool DefaultChecked { get; set; } = true;

    /// <summary>
    /// Изчерпаният продукт се крие ИЗЦЯЛО — и от показването, и от цената
    /// (Р218). Пак само флаг: прилага го магазинът, в следващата задача.
    /// </summary>
    public bool HideOutOfStock { get; set; }

    /// <summary>Съставът. Закачанията са другата таблица (`ProductBundle`).</summary>
    public List<BundleItem> Items { get; set; } = [];

    public string AuditEntityType => AuditType;
}
