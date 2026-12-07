namespace Pero.Domain.Media;

/// <summary>
/// Разпознава формата на изображение по първите му байтове.
///
/// Разширението на файла и `Content-Type`, който браузърът праща, са това,
/// което качващият е **казал** — не проверка. `.exe`, преименуван на `.jpg`,
/// идва с разширение `.jpg` и `Content-Type: image/jpeg`, защото браузърът
/// просто поглежда името. Единственото, което не лъже, е съдържанието.
/// </summary>
public static class ImageSignatures
{
    /// <summary>
    /// Колко байта трябва да се прочетат, за да се реши. AVIF държи марката
    /// си на отместване осем — дванайсет стигат, шестнайсет са с резерв.
    /// </summary>
    public const int RequiredBytes = 16;

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Приетите формати и разширенията им. Всичко извън този списък се
    /// отказва — включително TIFF и BMP, които са валидни изображения, но
    /// никой не ги качва в магазин, а всеки нов формат е нова повърхност
    /// за декодера.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> Razshireniya =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["image/jpeg"] = ".jpg",
            ["image/png"] = ".png",
            ["image/gif"] = ".gif",
            ["image/webp"] = ".webp",
            ["image/avif"] = ".avif",
        };

    /// <summary>
    /// Типът, разпознат по съдържанието, или null, ако началото не отговаря
    /// на нито един приет формат.
    /// </summary>
    public static string? DetectContentType(ReadOnlySpan<byte> start)
    {
        if (Zapochva(start, Jpeg))
        {
            return "image/jpeg";
        }

        if (Zapochva(start, Png))
        {
            return "image/png";
        }

        if (Tekst(start, 0, "GIF87a") || Tekst(start, 0, "GIF89a"))
        {
            return "image/gif";
        }

        // WebP и AVIF не носят подписа си в самото начало: WebP е RIFF
        // контейнер с марка на осми байт, AVIF е ISO-BMFF с „ftyp“ на
        // четвърти. Проверка само на първите четири байта би ги сбъркала с
        // всеки друг RIFF или MP4 файл.
        if (Tekst(start, 0, "RIFF") && Tekst(start, 8, "WEBP"))
        {
            return "image/webp";
        }

        if (Tekst(start, 4, "ftyp") && (Tekst(start, 8, "avif") || Tekst(start, 8, "avis")))
        {
            return "image/avif";
        }

        return null;
    }

    /// <summary>Разширението за приет тип, или null, ако типът не е приет.</summary>
    public static string? ExtensionFor(string contentType) =>
        Razshireniya.TryGetValue(contentType, out var razshirenie) ? razshirenie : null;

    public static bool IsSupported(string contentType) => ExtensionFor(contentType) is not null;

    /// <summary>Приетите типове — за съобщението към потребителя и за Swagger.</summary>
    public static IReadOnlyCollection<string> Supported => (IReadOnlyCollection<string>)Razshireniya.Keys;

    private static bool Zapochva(ReadOnlySpan<byte> kade, ReadOnlySpan<byte> podpis) =>
        kade.Length >= podpis.Length && kade[..podpis.Length].SequenceEqual(podpis);

    private static bool Tekst(ReadOnlySpan<byte> kade, int otmestvane, string ascii)
    {
        if (kade.Length < otmestvane + ascii.Length)
        {
            return false;
        }

        for (var i = 0; i < ascii.Length; i++)
        {
            if (kade[otmestvane + i] != (byte)ascii[i])
            {
                return false;
            }
        }

        return true;
    }
}
