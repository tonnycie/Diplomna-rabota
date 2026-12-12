using Pero.Domain.Common;

namespace Pero.Domain.Catalog;

/// <summary>
/// Свойство на продукта: ред от таблицата със спецификации (решение Р43).
///
/// Една таблица с две взаимно изключващи се колони: `AttributeValueId` за
/// речниковите видове (списък, много от списък, мостра) и `RawValue` за
/// текст, число и да/не. Проверка в базата, че точно едната е попълнена.
///
/// Две отделни таблици биха значели два пътя за едно и също питане — „какви
/// свойства има този продукт“ — а всяко място, което чете спецификации,
/// трябва да задава именно него.
/// </summary>
public class ProductAttributeValue : BaseEntity
{
    public Guid ProductId { get; set; }

    public Product? Product { get; set; }

    public Guid AttributeId { get; set; }

    public ProductAttribute? Attribute { get; set; }

    /// <summary>Попълнено при речников вид. Тогава `RawValue` е празно.</summary>
    public Guid? AttributeValueId { get; set; }

    public AttributeValue? AttributeValue { get; set; }

    /// <summary>
    /// Попълнено при текст, число и да/не. Числото се пази като низ, но
    /// минава проверка при запис — мерната единица е на атрибута (Р36),
    /// затова тук стои „139“, не „139 мм“. Инак сортиране и лента „от–до“ в
    /// Етап 7 са невъзможни.
    /// </summary>
    public string? RawValue { get; set; }
}
