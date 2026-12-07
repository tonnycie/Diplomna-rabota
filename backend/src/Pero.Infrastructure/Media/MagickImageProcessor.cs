using ImageMagick;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Media;

namespace Pero.Infrastructure.Media;

/// <summary>
/// Обработка през ImageMagick (решение Р4). Операциите са синхронни нарочно:
/// те са работа на процесора, не чакане на вход-изход, и `async` обвивка
/// върху тях само би заблудила четящия, че някъде се чака.
/// </summary>
public class MagickImageProcessor : IImageProcessor
{
    /// <summary>Качество на JPEG при прекодиране — достатъчно, за да не се вижда разликата.</summary>
    private const uint KachestvoJpeg = 92;

    /// <summary>
    /// Качество на WebP версиите. Осемдесет и две е мястото, където кривата на
    /// размера се пречупва: над него файлът расте бързо, а разликата се вижда
    /// само при сравнение едно до друго.
    /// </summary>
    private const uint KachestvoWebp = 82;

    private readonly ILogger<MagickImageProcessor> _logger;

    static MagickImageProcessor()
    {
        // ImageMagick сам отказва изображение над тези граници, преди да
        // е заделил паметта за него. Това е вторият ред защита след
        // проверката на заглавието: ако някой формат излъже за размерите си,
        // лимитът пази процеса от това да бъде изяден от един файл.
        ResourceLimits.Width = (ulong)MediaLimits.MaxDimension;
        ResourceLimits.Height = (ulong)MediaLimits.MaxDimension;
        ResourceLimits.Memory = 256 * 1024 * 1024;
    }

    public MagickImageProcessor(ILogger<MagickImageProcessor> logger) => _logger = logger;

    public ImageInfo ReadInfo(Stream content)
    {
        var info = new MagickImageInfo(content);

        return new ImageInfo((int)info.Width, (int)info.Height, Tip(info.Format));
    }

    public ProcessedImage Strip(Stream content)
    {
        using var snimka = new MagickImage(content);

        Pochisti(snimka);

        if (snimka.Format is MagickFormat.Jpeg or MagickFormat.Jpg)
        {
            snimka.Quality = KachestvoJpeg;
        }

        var tip = Tip(snimka.Format);

        return new ProcessedImage(
            snimka.ToByteArray(),
            (int)snimka.Width,
            (int)snimka.Height,
            tip,
            ImageSignatures.ExtensionFor(tip) ?? ".bin");
    }

    public ProcessedImage CreateWebp(Stream content, int maxWidth)
    {
        if (maxWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxWidth), "Широчината трябва да е положителна.");
        }

        using var snimka = new MagickImage(content);

        Pochisti(snimka);

        if (snimka.Width > (uint)maxWidth)
        {
            // Нулата за височина значи „изчисли я по съотношението“. По-добре
            // отколкото да я сметнем сами и да я подадем: тогава две
            // закръглявания — нашето и неговото — могат да се разминат с
            // пиксел и записаните размери да не отговарят на файла.
            snimka.Resize((uint)maxWidth, 0);
        }

        snimka.Format = MagickFormat.WebP;
        snimka.Quality = KachestvoWebp;

        return new ProcessedImage(
            snimka.ToByteArray(),
            (int)snimka.Width,
            (int)snimka.Height,
            "image/webp",
            ".webp");
    }

    private static void Pochisti(MagickImage snimka)
    {
        // Редът тук е важен и лесно се обърква. Ориентацията на снимка от
        // телефон живее в EXIF полето Orientation — AutoOrient я прилага
        // върху самите пиксели. Ако Strip мине първи, полето изчезва заедно с
        // останалите метаданни и снимката остава легнала на една страна,
        // завинаги.
        snimka.AutoOrient();

        // Strip маха EXIF, IPTC, XMP и коментарите. В EXIF на снимка от
        // телефон стоят GPS координатите на мястото, където е направена — за
        // продуктова снимка това обикновено е домашният адрес на собственика
        // на магазина, качен публично, без той да знае.
        snimka.Strip();

        // Strip оставя ICC профила, защото той влияе на цветовете. За снимка
        // в уеб sRGB е даденост, а профилът е няколко килобайта на файл —
        // при четири версии на снимка това е забележимо.
        snimka.RemoveProfile("icc");
        snimka.RemoveProfile("icm");
    }

    private static string Tip(MagickFormat format) => format switch
    {
        MagickFormat.Jpeg or MagickFormat.Jpg => "image/jpeg",
        MagickFormat.Png or MagickFormat.Png8 or MagickFormat.Png24 or MagickFormat.Png32 => "image/png",
        MagickFormat.Gif or MagickFormat.Gif87 => "image/gif",
        MagickFormat.WebP => "image/webp",
        MagickFormat.Avif => "image/avif",

        // Дотук се стига само ако проверката по съдържание е пропуснала нещо.
        _ => "application/octet-stream",
    };
}
