using Pero.Domain.Common;

namespace Pero.Domain.Catalog;

/// <summary>
/// Описание, разделено на „Прочети повече“ (Р197): `Visible` се вижда веднага,
/// `Rest` чака бутона. `Rest` е `null`, когато няма какво да се крие.
/// </summary>
public readonly record struct ReadMoreParts(string Visible, string? Rest);

/// <summary>
/// Маркерът стои в самия текст, а не в отделно поле: така редакторът го мести с
/// останалото и копието на продукта го носи.
/// </summary>
public static class ReadMore
{
    /// <summary>
    /// Дели HTML, минал през <see cref="HtmlSanitizer.Clean"/>: там маркерът е
    /// най-много един и никога не е вътре в друг етикет, затова и двете части са
    /// цели.
    /// </summary>
    public static ReadMoreParts Split(string? html)
    {
        // `<p></p>` е текст за базата, но не и за купувача: заглавие „Описание“
        // над нищо е по-лошо от липсваща секция.
        if (string.IsNullOrEmpty(html) || HtmlText.Plain(html).Length == 0)
        {
            return new ReadMoreParts(string.Empty, null);
        }

        var myasto = html.IndexOf(HtmlSanitizer.ReadMoreMarker, StringComparison.Ordinal);

        if (myasto < 0)
        {
            return new ReadMoreParts(html, null);
        }

        var vidimo = html[..myasto];
        var ostatak = html[(myasto + HtmlSanitizer.ReadMoreMarker.Length)..];

        return HtmlText.Plain(vidimo).Length == 0 || HtmlText.Plain(ostatak).Length == 0
            ? new ReadMoreParts(vidimo + ostatak, null)
            : new ReadMoreParts(vidimo, ostatak);
    }
}
