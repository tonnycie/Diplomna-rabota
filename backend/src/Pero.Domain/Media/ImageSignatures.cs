using System.Buffers.Binary;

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

            // Приема се, но на диска отива като JPEG: повечето браузъри не го
            // показват (Р183).
            ["image/heic"] = ".heic",
        };

    /// <summary>
    /// Марките, които казват КАК е кодирана снимката. `mif1` нарочно я няма:
    /// тя значи само „снимка в този контейнер“ и стои и в AVIF, и в HEIC.
    /// </summary>
    private static readonly string[] MarkiAvif = ["avif", "avis"];

    private static readonly string[] MarkiHeic = ["heic", "heix", "heim", "heis"];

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

        // WebP, AVIF и HEIC не носят подписа си в самото начало: WebP е RIFF
        // контейнер с марка на осми байт, другите два са ISO-BMFF с „ftyp“ на
        // четвърти. Проверка само на първите четири байта би ги сбъркала с
        // всеки друг RIFF или MP4 файл.
        if (Tekst(start, 0, "RIFF") && Tekst(start, 8, "WEBP"))
        {
            return "image/webp";
        }

        if (Tekst(start, 4, "ftyp"))
        {
            // AVIF е първи: файл с двете марки се показва от браузърите такъв,
            // какъвто е, и няма защо да става JPEG.
            if (ImaMarka(start, MarkiAvif))
            {
                return "image/avif";
            }

            if (ImaMarka(start, MarkiHeic))
            {
                return "image/heic";
            }
        }

        return null;
    }

    /// <summary>Разширението за приет тип, или null, ако типът не е приет.</summary>
    public static string? ExtensionFor(string contentType) =>
        Razshireniya.TryGetValue(contentType, out var razshirenie) ? razshirenie : null;

    public static bool IsSupported(string contentType) => ExtensionFor(contentType) is not null;

    /// <summary>Приетите типове — за съобщението към потребителя и за Swagger.</summary>
    public static IReadOnlyCollection<string> Supported => (IReadOnlyCollection<string>)Razshireniya.Keys;

    /// <summary>
    /// Дали някоя от марките стои в началната кутия `ftyp`: основната на байт
    /// осем или съвместимите от байт шестнайсет до края ѝ.
    ///
    /// Гледат се всички, защото част от програмите пишат `mif1` за основна и
    /// оставят `avif` само сред съвместимите (Д31). Извън кутията не се гледа:
    /// „avif“, срещнато по-навътре, е съдържание, а не марка.
    /// </summary>
    private static bool ImaMarka(ReadOnlySpan<byte> start, string[] marki)
    {
        if (EdnaOt(start, 8, marki))
        {
            return true;
        }

        // Дължината идва от файла, тоест от качващия. Затова четенето спира и
        // в края на масива, каквото и да пише в нея.
        var kray = Math.Min(BinaryPrimitives.ReadUInt32BigEndian(start), start.Length);

        for (var i = 16; i + 4 <= kray; i += 4)
        {
            if (EdnaOt(start, i, marki))
            {
                return true;
            }
        }

        return false;
    }

    private static bool EdnaOt(ReadOnlySpan<byte> kade, int otmestvane, string[] marki)
    {
        foreach (var marka in marki)
        {
            if (Tekst(kade, otmestvane, marka))
            {
                return true;
            }
        }

        return false;
    }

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
