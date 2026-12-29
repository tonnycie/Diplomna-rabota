using System.Text.RegularExpressions;

namespace Pero.Domain.Feeds;

/// <summary>
/// Пътищата в хранилището на генерираните фидове: `<ид на фида>.<xml|tsv>` и
/// временните им `<...>.tmp-<суфикс>` по време на запис.
/// </summary>
public static partial class FeedFilePaths
{
    [GeneratedRegex("^[0-9a-f]{32}\\.(xml|tsv)(\\.tmp-[0-9a-f]{32})?$")]
    private static partial Regex Shablon();

    public static string For(Guid feedId, FeedFormat format) =>
        $"{feedId:N}.{(format == FeedFormat.Tsv ? FeedTsvWriter.Razshirenie : FeedXmlWriter.Razshirenie)}";

    public static bool IsSafe(string? path) =>
        !string.IsNullOrEmpty(path) && Shablon().IsMatch(path);
}
