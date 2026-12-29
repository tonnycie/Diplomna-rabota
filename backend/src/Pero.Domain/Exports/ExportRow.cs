using Pero.Domain.Catalog;

namespace Pero.Domain.Exports;

/// <summary>
/// Видът на реда в експортния файл. Следва схемата на WooCommerce
/// (`01-woocommerce-csv.md`): продукт без избор на вариант е един ред;
/// продукт с няколко варианта е ред-родител плюс по един ред за вариант, с
/// колоната „Родителски“. „Нашият формат“ ползва същата схема със свои
/// имена — една и съща механика за четене и писане.
/// </summary>
public enum ExportRowKind
{
    /// <summary>Продукт с един вариант — всичко в един ред (WC: simple).</summary>
    Prost,

    /// <summary>Ред-родител на продукт с варианти (WC: variable). Без цена и наличност.</summary>
    Roditel,

    /// <summary>Ред на отделен вариант (WC: variation), сочи родителя си.</summary>
    Variaciya,
}

/// <summary>Една ос на вариант: име на атрибута и стойността за този ред.</summary>
public sealed record ExportAxisValue(string AttributeName, string ValueName);

/// <summary>
/// Един ред от експорта, сглобен и сплескан: продуктът, вариантът му (ако
/// редът е на вариант) и всичко, което идва от съседни таблици — пътища на
/// категории, имена на марки и тагове, адреси на снимки. Регистърът на
/// колоните (<see cref="ExportColumns"/>) чете само оттук: услугата събира
/// данните със заявки, а кое поле как се казва и как се форматира стои в
/// домейна, на едно място.
/// </summary>
public sealed class ExportRow
{
    public required ExportRowKind Kind { get; init; }

    public required Product Product { get; init; }

    /// <summary>Вариантът на реда. Null само при ред-родител.</summary>
    public ProductVariant? Variant { get; init; }

    /// <summary>Пътищата на категориите като „Родител &gt; Дете“, основната първа.</summary>
    public IReadOnlyList<string> CategoryPaths { get; init; } = [];

    /// <summary>Имената на марките, основната първа.</summary>
    public IReadOnlyList<string> BrandNames { get; init; } = [];

    public string? SeriesName { get; init; }

    public IReadOnlyList<string> TagNames { get; init; } = [];

    /// <summary>
    /// Абсолютните адреси на снимките от галерията, главната първа — както
    /// WooCommerce ги чака в „Изображения“. Абсолютни, защото файлът отива в
    /// чужда система, която нашия относителен `/media/...` не може да отвори.
    /// </summary>
    public IReadOnlyList<string> ImageUrls { get; init; } = [];

    /// <summary>
    /// Осите на реда: при вариант — стойностите му; при родител — всички оси
    /// на продукта с ВСИЧКИ стойности на всяка (WooCommerce ги изброява на
    /// родителя със „ | “ между тях).
    /// </summary>
    public IReadOnlyList<ExportAxisValue> Axes { get; init; } = [];

    /// <summary>
    /// Спецификациите (атрибут → стойности), които не са оси. Излизат като
    /// допълнителни атрибутни колони след осите.
    /// </summary>
    public IReadOnlyList<ExportAxisValue> Specs { get; init; } = [];

    /// <summary>Кодовете (SKU, а без код — номерът като `id:N`) на „По-скъпи“.</summary>
    public IReadOnlyList<string> Upsells { get; init; } = [];

    /// <summary>Кодовете на „Кръстосани продажби“ (допълващите).</summary>
    public IReadOnlyList<string> CrossSells { get; init; } = [];

    /// <summary>
    /// Дали редът „може да се купи“ по логиката на витрината
    /// (StockAvailability) — колоната „В наличност?“ чете това, не суровите
    /// колони, за да не се разминава файлът с магазина.
    /// </summary>
    public bool MozheDaSeKupi { get; init; }
}
