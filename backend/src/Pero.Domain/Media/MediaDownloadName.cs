namespace Pero.Domain.Media;

/// <summary>
/// С какво име се сваля файлът.
///
/// Името е на човека, а разширението е на наистина записания файл: HEIC се пази
/// като JPEG (Р183), а подписът може да е казал друго и от името, с което
/// файлът е дошъл (Р15). С грешно разширение той не се отваря.
/// </summary>
public static class MediaDownloadName
{
    /// <summary>
    /// Само тези се махат. Без списъка „26.12.2026_12.21.40_REC“ губи края си:
    /// всичко след последната точка изглежда като разширение.
    /// </summary>
    private static readonly HashSet<string> Poznati = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".avif", ".gif", ".heic", ".heif", ".pdf", ".docx",
    };

    /// <param name="originalFileName">Името, с което файлът е качен.</param>
    /// <param name="storedPath">Пътят в хранилището: от него се взима само разширението.</param>
    public static string Za(string originalFileName, string storedPath)
    {
        var segashno = Path.GetExtension(originalFileName);
        var istinsko = Path.GetExtension(storedPath);

        if (Ednakvi(segashno, istinsko))
        {
            return originalFileName;
        }

        // Име, което е само разширение („.heic“), се пази цяло: иначе не остава
        // нищо пред точката.
        var imaKakvoDaMahne = Poznati.Contains(segashno)
            && segashno.Length < originalFileName.Length;

        return (imaKakvoDaMahne ? originalFileName[..^segashno.Length] : originalFileName)
            + istinsko;
    }

    private static bool Ednakvi(string edno, string drugo) =>
        string.Equals(BezE(edno), BezE(drugo), StringComparison.OrdinalIgnoreCase);

    /// <summary>`.jpeg` и `.jpg` са едно и също.</summary>
    private static string BezE(string razshirenie) =>
        string.Equals(razshirenie, ".jpeg", StringComparison.OrdinalIgnoreCase)
            ? ".jpg"
            : razshirenie;
}
