using System.Text.RegularExpressions;

namespace Pero.Domain.Imports;

/// <summary>
/// Пътищата в хранилището на качените импортни файлове: `<ид на пуска>.csv`,
/// нищо друго. Правилото е пазачът на <c>FolderFileStorage</c> — път, който не
/// е в този формат, изобщо не се опитва.
/// </summary>
public static partial class ImportFilePaths
{
    [GeneratedRegex("^[0-9a-f]{32}\\.csv$")]
    private static partial Regex Shablon();

    public static string For(Guid runId) => $"{runId:N}.csv";

    public static bool IsSafe(string? path) =>
        !string.IsNullOrEmpty(path) && Shablon().IsMatch(path);
}
