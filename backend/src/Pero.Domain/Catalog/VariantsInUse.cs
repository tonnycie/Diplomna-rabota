using System.Linq.Expressions;

namespace Pero.Domain.Catalog;

/// <summary>
/// С кои варианти работи продуктът (Р211).
///
/// Засега магазинът е без избор на вариант: всеки продукт има един включен, а
/// останалите са изключени и чакат. Който брои, показва или копира варианти,
/// пита тук, за да не се върнат те през задната врата.
/// </summary>
public static class VariantsInUse
{
    /// <summary>
    /// Включените, а при продукт, на който всички са изключени, всичките: той пак
    /// трябва да може да се отвори и поправи в панела.
    /// </summary>
    public static readonly Expression<Func<ProductVariant, bool>> VUpotreba =
        variant => variant.IsActive || !variant.Product!.Variants.Any(drug => drug.IsActive);
}
