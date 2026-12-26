using Pero.Domain.Catalog;

namespace Pero.Application.Catalog;

/// <summary>
/// Текстът за зает артикулен номер. Един и същ отказ идва от две услуги — от
/// продукта и от варианта — и два преписа биха се разминали при първата
/// промяна.
/// </summary>
internal static class SkuMessages
{
    /// <summary>
    /// Кошчето се казва изрично (Р173): иначе служителят търси в списъка
    /// продукт, който не вижда.
    /// </summary>
    public static string Taken(string sku, ProductStatus holder) =>
        holder == ProductStatus.Trashed
            ? $"Артикулният номер „{sku}“ е зает от продукт в кошчето. Върни го или избери друг номер."
            : $"Артикулен номер „{sku}“ вече се ползва. Номерът е уникален в целия магазин.";
}
