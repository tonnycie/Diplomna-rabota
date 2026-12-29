using System.Text.RegularExpressions;

namespace Pero.Domain.Imports;

/// <summary>
/// Чисти Gutenberg коментарите от описания, идващи от WordPress (решение 20):
/// `&lt;!-- wp:paragraph --&gt;`, `&lt;!-- /wp:list --&gt;` и блокът с JSON
/// настройки след името. Те са бележки на чуждия редактор, не съдържание — у
/// нас биха били шум, който HtmlSanitizer и без това не пуска, но по-чисто е
/// изобщо да не стигат до него.
/// </summary>
public static partial class GutenbergText
{
    [GeneratedRegex(@"<!--\s*/?wp:[^>]*-->", RegexOptions.Singleline)]
    private static partial Regex WpKomentari();

    public static string Clean(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return string.Empty;
        }

        return WpKomentari().Replace(html, string.Empty).Trim();
    }
}
