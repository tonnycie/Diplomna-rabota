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
    /// <summary>
    /// Качество на оригинала при прекодиране, за JPEG и за анимиран WebP —
    /// достатъчно, за да не се вижда разликата.
    /// </summary>
    private const uint KachestvoOriginal = 92;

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
        var baytove = Prochetni(content);
        var tip = ImageSignatures.DetectContentType(baytove);

        if (Animatsiya(baytove, tip) is { } animatsiya)
        {
            return new ImageInfo(
                animatsiya.Shirochina, animatsiya.Visochina, tip!, animatsiya.Kadri);
        }

        var info = new MagickImageInfo(baytove);

        // Подписът е пред библиотеката: за AVIF с маркер `mif1` тя казва
        // „HEIC“, също като за истински HEIC (Д31).
        return new ImageInfo((int)info.Width, (int)info.Height, tip ?? Tip(info.Format));
    }

    public ProcessedImage Strip(Stream content)
    {
        var baytove = Prochetni(content);
        var tip = ImageSignatures.DetectContentType(baytove);

        if (Animatsiya(baytove, tip) is not null)
        {
            return PochistiAnimatsiya(baytove, tip!);
        }

        using var snimka = new MagickImage(baytove);

        Pochisti(snimka);

        if (tip == "image/heic")
        {
            // JPEG няма прозрачност. Без изричен фон прозрачното става черно.
            VarhuByalo(snimka);
            snimka.Format = MagickFormat.Jpeg;
        }
        else if (tip == "image/avif")
        {
            // Изрично, а не както го е познала библиотеката: при маркер `mif1`
            // тя го смята за HEIC, а HEIC не може да записва.
            snimka.Format = MagickFormat.Avif;
        }

        if (snimka.Format is MagickFormat.Jpeg or MagickFormat.Jpg)
        {
            snimka.Quality = KachestvoOriginal;
        }

        var izhoden = Tip(snimka.Format);

        return new ProcessedImage(
            snimka.ToByteArray(),
            (int)snimka.Width,
            (int)snimka.Height,
            izhoden,
            ImageSignatures.ExtensionFor(izhoden) ?? ".bin");
    }

    public ProcessedImage CreateWebp(Stream content, int maxWidth, bool animated = false)
    {
        if (maxWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxWidth), "Широчината трябва да е положителна.");
        }

        var baytove = Prochetni(content);
        var tip = ImageSignatures.DetectContentType(baytove);

        if (Animatsiya(baytove, tip) is not null)
        {
            return VersiyaNaAnimatsiya(baytove, tip!, maxWidth, animated);
        }

        using var snimka = new MagickImage(baytove);

        Pochisti(snimka);

        if (tip == "image/heic")
        {
            // Както в оригинала: двете не бива да изглеждат различно.
            VarhuByalo(snimka);
        }

        Svii(snimka, maxWidth);

        snimka.Format = MagickFormat.WebP;
        snimka.Quality = KachestvoWebp;

        return new ProcessedImage(
            snimka.ToByteArray(),
            (int)snimka.Width,
            (int)snimka.Height,
            "image/webp",
            ".webp");
    }

    /// <summary>
    /// Платното и броят на кадрите, или null, ако файлът не е анимация (Д29).
    /// Пикселите не се четат: точно по този отговор се решава дали може.
    /// </summary>
    private static (int Shirochina, int Visochina, int Kadri)? Animatsiya(
        byte[] baytove,
        string? tip)
    {
        if (tip is not ("image/gif" or "image/webp"))
        {
            return null;
        }

        // Един обикновен WebP няма блокове с кадри и не бива да плаща за
        // проверката.
        var kadriVWebp = tip == "image/webp" ? WebpContainer.CountFrames(baytove) : 0;

        if (tip == "image/webp" && kadriVWebp <= 1)
        {
            return null;
        }

        using var parvi = new MagickImageCollection();

        parvi.Ping(baytove, SamoKadri(1));

        // `Page` е платното. Ширината на самия кадър не върши работа: GIF с
        // кадър 300×200 може да иска платно 9000×9000.
        var platno = parvi[0].Page;

        var kadri = tip == "image/webp"
            ? kadriVWebp
            : BroyKadriVGif(baytove, platno.Width, platno.Height);

        return kadri > 1
            ? ((int)platno.Width, (int)platno.Height, kadri)
            : null;
    }

    /// <summary>
    /// Броенето спира, щом кадрите станат повече, отколкото таванът допуска.
    /// GIF от тринайсет мегабайта може да носи шестстотин хиляди кадъра, а
    /// библиотеката заделя памет за всеки, дори без пикселите му: преброени
    /// докрай, те изяждат петнайсет гигабайта, преди таванът да ги е видял.
    /// </summary>
    private static int BroyKadriVGif(byte[] baytove, uint shirochina, uint visochina)
    {
        // Под най-малката приета страна файлът и без това се отказва.
        var pikseli = Math.Max(shirochina, MediaLimits.MinDimension)
            * Math.Max(visochina, MediaLimits.MinDimension);

        // До хиляда се брои винаги, за да казва отказът истинското число.
        var dokade = Math.Max(1000, (MediaLimits.MaxPixels / pikseli) + 1);

        using var kadri = new MagickImageCollection();

        kadri.Ping(baytove, SamoKadri((uint)dokade));

        return kadri.Count;
    }

    private static MagickReadSettings SamoKadri(uint broy) => new()
    {
        FrameIndex = 0,
        FrameCount = broy,
    };

    /// <summary>
    /// Оригиналът на анимация: същият формат, брой кадри, времена и повторения.
    /// </summary>
    private ProcessedImage PochistiAnimatsiya(byte[] baytove, string tip)
    {
        using var kadri = new MagickImageCollection(baytove);

        var platno = kadri[0].Page;
        var eWebp = tip == "image/webp";

        if (eWebp)
        {
            // Записът на WebP сам решава коя част от кадъра да пази и за това
            // му трябват цели кадри. GIF се оставя с неговите: изравнен, той
            // би пораснал многократно.
            kadri.Coalesce();
        }

        var profil = ProfilOtKonteynera(baytove, tip);

        // За анимиран WebP библиотеката не казва дали е без загуби, а качество
        // сто значи точно това.
        var kachestvo = WebpContainer.HasLosslessFrame(baytove) ? 100 : KachestvoOriginal;

        foreach (var kadar in kadri)
        {
            Pochisti(kadar, profil);

            if (eWebp)
            {
                kadar.Quality = kachestvo;
            }
        }

        return new ProcessedImage(
            kadri.ToByteArray(eWebp ? MagickFormat.WebP : MagickFormat.Gif),
            (int)platno.Width,
            (int)platno.Height,
            tip,
            ImageSignatures.ExtensionFor(tip)!);
    }

    private ProcessedImage VersiyaNaAnimatsiya(
        byte[] baytove,
        string tip,
        int maxWidth,
        bool animirana)
    {
        using var kadri = animirana
            ? new MagickImageCollection(baytove)
            : new MagickImageCollection(baytove, SamoKadri(1));

        // Преди свиването: кадрите на GIF често са само разликата от предишния
        // и свити поотделно излизат с различни размери. И за първия кадър е
        // нужно, защото и той може да е по-малък от платното.
        kadri.Coalesce();

        var profil = ProfilOtKonteynera(baytove, tip);

        foreach (var kadar in kadri)
        {
            Pochisti(kadar, profil);
            Svii(kadar, maxWidth);

            // На всеки кадър: качеството на първия не важи за останалите.
            kadar.Quality = KachestvoWebp;
        }

        return new ProcessedImage(
            kadri.ToByteArray(MagickFormat.WebP),
            (int)kadri[0].Width,
            (int)kadri[0].Height,
            "image/webp",
            ".webp");
    }

    private static ColorProfile? ProfilOtKonteynera(byte[] baytove, string tip) =>
        tip == "image/webp" && WebpContainer.ColorProfile(baytove) is { } profil
            ? new ColorProfile(profil)
            : null;

    private static void Svii(IMagickImage<byte> snimka, int maxWidth)
    {
        if (snimka.Width > (uint)maxWidth)
        {
            // Нулата за височина значи „изчисли я по съотношението“. По-добре
            // отколкото да я сметнем сами и да я подадем: тогава две
            // закръглявания — нашето и неговото — могат да се разминат с
            // пиксел и записаните размери да не отговарят на файла.
            snimka.Resize((uint)maxWidth, 0);
        }
    }

    private static void VarhuByalo(IMagickImage<byte> snimka)
    {
        snimka.BackgroundColor = MagickColors.White;
        snimka.Alpha(AlphaAction.Remove);
    }

    /// <param name="profil">
    /// Профилът на файла, когато библиотеката не го е сложила на кадъра.
    /// </param>
    private void Pochisti(IMagickImage<byte> snimka, ColorProfile? profil = null)
    {
        // Редът тук е важен и лесно се обърква. Ориентацията на снимка от
        // телефон живее в EXIF полето Orientation — AutoOrient я прилага
        // върху самите пиксели. Ако Strip мине първи, полето изчезва заедно с
        // останалите метаданни и снимката остава легнала на една страна,
        // завинаги.
        snimka.AutoOrient();

        // И цветовете са преди Strip, по същата причина: той маха и ICC
        // профила, а без него никой вече не знае какво значат числата. Червено
        // #C83232, снимано в Adobe RGB, в sRGB се пише #E82E2E (Д30).
        KamSrgb(snimka, profil);

        // Strip маха EXIF, IPTC, XMP, коментарите и цветовия профил. В EXIF на
        // снимка от телефон стоят GPS координатите на мястото, където е
        // направена — за продуктова снимка това обикновено е домашният адрес
        // на собственика на магазина, качен публично, без той да знае.
        //
        // Профилът вече не е нужен: пикселите са в sRGB, а това е цветът, който
        // браузърът приема, когато профил няма.
        snimka.Strip();
    }

    private void KamSrgb(IMagickImage<byte> snimka, ColorProfile? profil)
    {
        try
        {
            if (profil is not null && snimka.GetColorProfile() is null)
            {
                snimka.SetProfile(profil);
            }

            // Профил за печат в екранна снимка (и обратното) е грешка на
            // програмата, която я е записала. Приложен, той сменя червеното със
            // синьо; браузърите го пренебрегват, значи и ние.
            if (snimka.GetColorProfile() is { } vgraden
                && (vgraden.ColorSpace == ColorSpace.CMYK) == (snimka.ColorSpace == ColorSpace.CMYK))
            {
                snimka.TransformColorSpace(ColorProfiles.SRGB);
            }
        }
        catch (Exception izklyuchenie)
            when (izklyuchenie is MagickException or NotSupportedException or ArgumentException)
        {
            // Повреден профил не е повредена снимка. Остават числата от файла,
            // тоест същото, което показва и браузърът.
            _logger.LogWarning(izklyuchenie, "Цветовият профил не се чете и е пропуснат.");
        }

        if (snimka.ColorSpace == ColorSpace.CMYK)
        {
            // Без профил превръщането е приблизително, но CMYK в уеб изобщо не
            // се показва еднакво.
            snimka.ColorSpace = ColorSpace.sRGB;
        }
    }

    /// <summary>
    /// Целият файл като масив. Чете се по няколко пъти: подпис, кадри, профил и
    /// чак тогава пиксели, а потокът би трябвало да се връща назад всеки път.
    /// </summary>
    private static byte[] Prochetni(Stream content)
    {
        if (content is MemoryStream pamet && pamet.Position == 0)
        {
            return pamet.ToArray();
        }

        using var kopie = new MemoryStream();

        content.CopyTo(kopie);

        return kopie.ToArray();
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
