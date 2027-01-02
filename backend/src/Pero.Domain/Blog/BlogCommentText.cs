using System.Text.RegularExpressions;

namespace Pero.Domain.Blog;

/// <summary>
/// Тялото на коментара (6.1): чист текст. Пази се каквото е написано — и `<`, и
/// `&`, — а показването го екранира; HTML не се приема за HTML никъде.
/// </summary>
public static partial class BlogCommentText
{
    /// <summary>
    /// Без бялото в краищата; повече от два поредни нови реда стават два (празен
    /// ред с интервали в него се брои за празен). Краят на реда е `\n`.
    /// </summary>
    public static string Izchisti(string? tekst)
    {
        if (string.IsNullOrEmpty(tekst))
        {
            return string.Empty;
        }

        var redove = tekst.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

        return MnogoRedove().Replace(redove, "\n\n").Trim();
    }

    [GeneratedRegex(@"\n(?:[ \t]*\n){2,}")]
    private static partial Regex MnogoRedove();
}
