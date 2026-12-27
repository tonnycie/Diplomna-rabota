namespace Pero.Domain.Catalog;

/// <summary>
/// Алтернативният текст на снимка в магазина (Р191).
///
/// Една снимка може да служи на два продукта с различен смисъл, затова своят
/// текст на продукта е с предимство. Без него важи този от библиотеката: иначе
/// написаното във „Файлове“ не стига до никого.
/// </summary>
public static class ImageAltText
{
    /// <returns>
    /// Null, когато няма нито един: какво стои тогава, решава мястото. На
    /// страницата е името на продукта, а в количката името вече е до снимката.
    /// </returns>
    public static string? Za(string? svoy, string? otBibliotekata)
    {
        if (!string.IsNullOrWhiteSpace(svoy))
        {
            return svoy;
        }

        return string.IsNullOrWhiteSpace(otBibliotekata) ? null : otBibliotekata;
    }
}
