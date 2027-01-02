using Pero.Domain.Common;

namespace Pero.Domain.Blog;

/// <summary>
/// Откъсът на статията в списъка (1.1). „Прочети повече“ казва докъде — така
/// авторът решава какво се вижда на картата. Без маркер е началото на текста.
/// </summary>
public static class BlogExcerpt
{
    /// <summary>Толкова знака, когато авторът не е казал докъде.</summary>
    public const int Dalzhina = 200;

    /// <summary>
    /// Чистият текст до маркера; ако няма маркер или преди него няма текст —
    /// първите 200 знака, отрязани на цяла дума, с „…“. Входът е минал през
    /// <see cref="HtmlSanitizer.CleanBlog"/>, затова маркерът е точно един низ.
    /// </summary>
    public static string Ot(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return string.Empty;
        }

        var myasto = html.IndexOf(HtmlSanitizer.ReadMoreMarker, StringComparison.Ordinal);

        if (myasto >= 0)
        {
            var predi = HtmlText.Plain(html[..myasto]);

            if (predi.Length > 0)
            {
                return predi;
            }
        }

        return Otryazhi(HtmlText.Plain(html));
    }

    private static string Otryazhi(string tekst)
    {
        if (tekst.Length <= Dalzhina)
        {
            return tekst;
        }

        // Следващият знак е интервал: думата свършва точно на границата.
        if (char.IsWhiteSpace(tekst[Dalzhina]))
        {
            return tekst[..Dalzhina].TrimEnd() + "…";
        }

        var otryazan = tekst[..Dalzhina];
        var interval = otryazan.LastIndexOf(' ');

        // Дума по-дълга от целия откъс: по-добре рязана, отколкото празна карта.
        return (interval > 0 ? otryazan[..interval].TrimEnd() : otryazan) + "…";
    }
}
