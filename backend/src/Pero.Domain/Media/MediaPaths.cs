using System.Globalization;
using System.Text.RegularExpressions;

namespace Pero.Domain.Media;

/// <summary>
/// Пътищата в хранилището: как се строят и как се проверяват.
///
/// Папки по година и месец, за да не се събере една папка с десет хиляди
/// файла. Името е от идентификатора на записа, никога от името, с което
/// файлът е дошъл: потребителско име на файл може да съдържа `..\`, нулев
/// байт или двеста знака кирилица.
/// </summary>
public static class MediaPaths
{
    /// <summary>
    /// Точният формат, който този клас строи: `2026/12/<32 шестнайсетични>.jpg`
    /// за оригинал и `2026/12/<32>-card.webp` за версия.
    ///
    /// Проверката е срещу този шаблон, а не срещу списък забранени неща. При
    /// „забрани `..`“ винаги остава някой запис, за който не си се сетил —
    /// `%2e%2e`, `....//`, обратна наклонена, нулев байт, UNC път. При
    /// „допусни само това“ не остава.
    /// </summary>
    private static readonly Regex Shablon = new(
        @"^[0-9]{4}/(0[1-9]|1[0-2])/[0-9a-f]{32}(-[a-z0-9]{1,16})?\.[a-z0-9]{2,5}$",
        RegexOptions.CultureInvariant,
        matchTimeout: TimeSpan.FromMilliseconds(100));

    public static string ForOriginal(Guid id, DateTimeOffset uploadedAt, string extension) =>
        $"{Papka(uploadedAt)}/{id:N}{Normalizirano(extension)}";

    public static string ForRendition(
        Guid id,
        DateTimeOffset uploadedAt,
        string variant,
        string extension) =>
        $"{Papka(uploadedAt)}/{id:N}-{variant}{Normalizirano(extension)}";

    /// <summary>
    /// Дали пътят е в формата на хранилището. Вика се и когато пътят идва от
    /// самата база: ако някога там попадне стойност отвън, четенето ѝ не
    /// бива да е първото място, където това се разбира.
    /// </summary>
    public static bool IsSafe(string? relativePath) =>
        !string.IsNullOrEmpty(relativePath) && Shablon.IsMatch(relativePath);

    private static string Papka(DateTimeOffset kogato)
    {
        var godina = kogato.Year.ToString("D4", CultureInfo.InvariantCulture);
        var mesec = kogato.Month.ToString("D2", CultureInfo.InvariantCulture);

        return $"{godina}/{mesec}";
    }

    private static string Normalizirano(string razshirenie)
    {
        var chisto = razshirenie.Trim().ToLowerInvariant();

        return chisto.StartsWith('.') ? chisto : "." + chisto;
    }
}
