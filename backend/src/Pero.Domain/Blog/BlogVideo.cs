using System.Text.RegularExpressions;

namespace Pero.Domain.Blog;

/// <summary>
/// Видеото в статията е само връзка към YouTube или Vimeo (решение 8). В
/// текста стои `data-video="youtube:ИД"` — ид, не адрес: адресът на плейъра се
/// строи от него и не може да сочи другаде.
/// </summary>
public static partial class BlogVideo
{
    public const string YouTube = "youtube";

    public const string Vimeo = "vimeo";

    /// <summary>Сайтът и ид-то, или `null` за всичко, което не е точно такова.</summary>
    public static (string Sayt, string Id)? Razberi(string? stoynost)
    {
        if (string.IsNullOrEmpty(stoynost))
        {
            return null;
        }

        var sapadenie = Shablon().Match(stoynost);

        if (!sapadenie.Success)
        {
            return null;
        }

        return sapadenie.Groups["yt"].Success
            ? (YouTube, sapadenie.Groups["yt"].Value)
            : (Vimeo, sapadenie.Groups["vm"].Value);
    }

    /// <summary>Страницата на видеото в самия сайт: връзката, която работи и без JavaScript.</summary>
    public static string NaSayta(string sayt, string id) => sayt == YouTube
        ? $"https://www.youtube.com/watch?v={id}"
        : $"https://vimeo.com/{id}";

    [GeneratedRegex(@"\A(?:youtube:(?<yt>[A-Za-z0-9_-]{11})|vimeo:(?<vm>[0-9]{6,12}))\z", RegexOptions.CultureInvariant)]
    private static partial Regex Shablon();
}
