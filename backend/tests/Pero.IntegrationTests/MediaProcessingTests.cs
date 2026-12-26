using ImageMagick;
using Microsoft.Extensions.Logging.Abstractions;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Media;
using Pero.Infrastructure.Media;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

/// <summary>
/// Обработката на изображения. Стои в интеграционните тестове, а не в unit
/// тестовете, по две причини: ползва истинска библиотека с нативен код, и
/// `Pero.UnitTests` нарочно не реферира `Pero.Infrastructure`.
///
/// Без колекция: нищо тук не пипа базата, значи няма защо да чака останалите.
/// </summary>
public class MediaProcessingTests
{
    /// <summary>
    /// JPEG 64 на 48 пиксела с EXIF: `Orientation` 6 („завъртяна на деветдесет
    /// градуса“) и GPS посоки.
    ///
    /// Вграден като байтове нарочно. Два опита файлът да се сглоби с
    /// Magick.NET се провалиха: при запис тя синхронизира EXIF полето
    /// `Orientation` със стойността на свойството, която за новосъздадена
    /// снимка е `Undefined` — и вписаната стойност изчезваше, преди файлът да
    /// съществува. Тестът тогава не проверяваше реда на операциите, а нищо.
    ///
    /// Този файл е направен отвън и е проверен: `orientation: 6`, `gps: N`.
    /// С прилагане на ориентацията от него излиза 48 на 64; без прилагане
    /// остава 64 на 48.
    /// </summary>
    private const string SnimkaSEksifBase64 = """
        /9j/4AAQSkZJRgABAQAAAQABAAD/4QBMRXhpZgAATU0AKgAAAAgAAgESAAMAAAABAAYAAIglAAQAAAABAAAAJgAAAAAAAgAB
        AAIAAAACTgAAAAADAAIAAAACRQAAAAAAAAD/2wBDAA0JCgsKCA0LCgsODg0PEyAVExISEyccHhcgLikxMC4pLSwzOko+MzZG
        NywtQFdBRkxOUlNSMj5aYVpQYEpRUk//2wBDAQ4ODhMREyYVFSZPNS01T09PT09PT09PT09PT09PT09PT09PT09PT09PT09P
        T09PT09PT09PT09PT09PT09PT0//wAARCAAwAEADASIAAhEBAxEB/8QAFQABAQAAAAAAAAAAAAAAAAAAAAf/xAAUEAEAAAAA
        AAAAAAAAAAAAAAAA/8QAFAEBAAAAAAAAAAAAAAAAAAAAAP/EABQRAQAAAAAAAAAAAAAAAAAAAAD/2gAMAwEAAhEDEQA/AKcA
        AAAAAAAAAAAAAAAAAAAAAAD/2Q==
        """;

    /// <summary>
    /// HEIC 48 на 64 пиксела след завъртане, с EXIF `Orientation` 6 и GPS:
    /// снимка, направена изправено с телефон.
    ///
    /// И тя е направена отвън: нашата библиотека чете HEIC, но не го записва.
    /// `internal`, защото същият файл се качва и по HTTP в `MediaLibraryTests`.
    /// </summary>
    internal const string SnimkaHeicBase64 = """
        AAAAHGZ0eXBoZWljAAAAAG1pZjFoZWljbWlhZgAAAchtZXRhAAAAAAAAACFoZGxyAAAAAAAAAABwaWN0AAAAAAAAAAAAAAAAAAAA
        ADRpbG9jAAAAAERAAAIAAQAAAAAB7AABAAAAAAAAADwAAgAAAAACKAABAAAAAAAAAE4AAAA4aWluZgAAAAAAAgAAABVpbmZlAgAA
        AAABAABodmMxAAAAABVpbmZlAgAAAQACAABFeGlmAAAAAA5waXRtAAAAAAABAAABB2lwcnAAAADmaXBjbwAAAHZodmNDAQNwAAAA
        kAAAAAAAHvAA/P34+AAADwNgAAEAGEABDAH//wNwAAADAJAAAAMAAAMAHroCQGEAAQAqQgEBA3AAAAMAkAAAAwAAAwAeoCCBBZbq
        5Ka5uAhoMCAAAAMDIAAAAwAhYgABAAZEAcFzwIkAAAATY29scm5jbHgAAQANAAaAAAAAFGlzcGUAAAAAAAAAQAAAAEAAAAAoY2xh
        cAAAAEAAAAABAAAAMAAAAAEAAAAAAAAAAv////AAAAACAAAAEHBpeGkAAAAAAwgICAAAAAlpcm90AwAAABlpcG1hAAAAAAAAAAEA
        AQaBAgMFhIYAAAAaaXJlZgAAAAAAAAAOY2RzYwACAAEAAQAAAJJtZGF0AAAAOCgBrwngFVuk/+wptf0ef/h1MwqiZnW5Yj0BNk/A
        /Azk+GY25GOi3SzfLo86ULKjEcOOPaqMWw+cAAAABkV4aWYAAE1NACoAAAAIAAIBEgADAAAAAQAGAACIJQAEAAAAAQAAACYAAAAA
        AAIAAQACAAAAAk4AAAAAAwACAAAAAkUAAAAAAAAA
        """;

    private readonly IImageProcessor _procesor =
        new MagickImageProcessor(NullLogger<MagickImageProcessor>.Instance);

    [Fact]
    public void Razmerite_se_chetat_ot_zaglavieto()
    {
        using var vhod = new MemoryStream(Snimka(300, 200, MagickFormat.Png));

        var info = _procesor.ReadInfo(vhod);

        Assert.Equal(300, info.Width);
        Assert.Equal(200, info.Height);
        Assert.Equal("image/png", info.ContentType);
    }

    [Fact]
    public void Versiyata_e_webp_s_pravilni_razmeri()
    {
        using var vhod = new MemoryStream(Snimka(1600, 1200, MagickFormat.Jpeg));

        var versiya = _procesor.CreateWebp(vhod, MediaVariants.ShirochinaPoVariant[MediaVariants.Card]);

        Assert.Equal(400, versiya.Width);
        Assert.Equal(300, versiya.Height);
        Assert.Equal("image/webp", versiya.ContentType);

        // Не само типът в записа, а и самите байтове трябва да са WebP.
        using var prochetena = new MagickImage(versiya.Bytes);

        Assert.Equal(MagickFormat.WebP, prochetena.Format);
    }

    [Fact]
    public void Malka_snimka_ne_se_uvelichava()
    {
        // Критерий 8 от готовността. Снимка 300 пиксела широка, разтеглена до
        // 1600, изглежда по-зле от липсваща и заема повече място.
        using var vhod = new MemoryStream(Snimka(300, 200, MagickFormat.Png));

        var versiya = _procesor.CreateWebp(vhod, MediaVariants.ShirochinaPoVariant[MediaVariants.Zoom]);

        Assert.Equal(300, versiya.Width);
        Assert.Equal(200, versiya.Height);
    }

    [Fact]
    public void Gps_koordinatite_izchezvat()
    {
        // Критерий 5. В EXIF на снимка от телефон стоят координатите на
        // мястото, където е направена — за продуктова снимка това обикновено
        // е домашният адрес на собственика на магазина.
        var baytove = Convert.FromBase64String(SnimkaSEksifBase64);

        // Първо се проверява, че координатите наистина са във файла. Без това
        // тестът е зелен и когато EXIF изобщо го няма — тоест доказва нищо,
        // точно както се оказа при първия му пуск.
        using (var predi = new MagickImage(baytove))
        {
            Assert.NotNull(predi.GetExifProfile()?.GetValue(ExifTag.GPSLatitudeRef));
        }

        using var vhod = new MemoryStream(baytove);

        var pochistena = _procesor.Strip(vhod);

        using var sled = new MagickImage(pochistena.Bytes);

        // Работи и когато профилът е махнат изцяло, и когато е останал празен.
        Assert.Null(sled.GetExifProfile()?.GetValue(ExifTag.GPSLatitudeRef));
        Assert.Null(sled.GetExifProfile()?.GetValue(ExifTag.GPSLongitudeRef));
    }

    [Fact]
    public void Orientaciyata_se_prilaga_predi_pochistvaneto()
    {
        // `Orientation` 6 значи „завъртяна на деветдесет градуса“. Ако Strip
        // мине преди AutoOrient, полето изчезва заедно с останалия EXIF и
        // снимката остава легнала на една страна — завинаги, защото
        // оригиналът вече е прекодиран.
        var baytove = Convert.FromBase64String(SnimkaSEksifBase64);

        // Диагностично: ако падне тук, развален е вграденият файл, не кодът.
        using (var predi = new MagickImage(baytove))
        {
            Assert.Equal(64u, predi.Width);
            Assert.Equal(48u, predi.Height);
            Assert.Equal(Orientation.RightTop, predi.Orientation);
        }

        using var vhod = new MemoryStream(baytove);

        var pochistena = _procesor.Strip(vhod);

        // Страните трябва да са разменени.
        Assert.Equal(48, pochistena.Width);
        Assert.Equal(64, pochistena.Height);
    }

    [Fact]
    public void Pochistvaneto_pazi_formata()
    {
        // PNG остава PNG: прозрачността и липсата на загуби са причината
        // някой да качи PNG, а не JPEG.
        using var vhod = new MemoryStream(Snimka(200, 200, MagickFormat.Png));

        var pochistena = _procesor.Strip(vhod);

        Assert.Equal("image/png", pochistena.ContentType);
        Assert.Equal(".png", pochistena.Extension);
    }

    [Fact]
    public void Nulava_shirochina_dava_izklyuchenie()
    {
        using var vhod = new MemoryStream(Snimka(100, 100, MagickFormat.Png));

        Assert.Throws<ArgumentOutOfRangeException>(() => _procesor.CreateWebp(vhod, 0));
    }

    // --- Анимацията (Д29, Р184) ------------------------------------------------

    [Theory]
    [InlineData(MagickFormat.Gif)]
    [InlineData(MagickFormat.WebP)]
    public void Animiraniyat_original_pazi_dvizhenieto(MagickFormat format)
    {
        var fayl = TestoviSnimki.Animatsiya(160, 107, format);

        var original = _procesor.Strip(new MemoryStream(fayl));

        using var predi = TestoviSnimki.Izravneni(fayl);
        using var sled = TestoviSnimki.Izravneni(original.Bytes);

        Assert.Equal(format, new MagickImageInfo(original.Bytes).Format);
        Assert.Equal(TestoviSnimki.Vremena.Length, sled.Count);
        Assert.Equal(TestoviSnimki.Milisekundi(predi), TestoviSnimki.Milisekundi(sled));
        Assert.All(sled, kadar =>
            Assert.Equal(TestoviSnimki.Povtoreniya, kadar.AnimationIterations));

        Assert.Equal((160, 107), (original.Width, original.Height));

        // И съдържанието на кадрите е същото, не само броят им.
        for (var i = 0; i < predi.Count; i++)
        {
            SashtiyatCvyat(Cvyat(predi[i], 25, 15), Cvyat(sled[i], 25, 15));
            SashtiyatCvyat(Cvyat(predi[i], 100, 80), Cvyat(sled[i], 100, 80));
        }
    }

    // --- Цветовете (Д30) -------------------------------------------------------

    [Fact]
    public void Cvetovete_se_prevrashtat_v_srgb_spored_profila()
    {
        using var snimka = new MagickImage(new MagickColor("#C83232"), 60, 40);
        snimka.SetProfile(ColorProfiles.AdobeRGB1998);

        var fayl = snimka.ToByteArray(MagickFormat.Png);

        // Числото #C83232 в Adobe RGB е по-наситено червено. В sRGB същият
        // цвят се пише #E82E2E; без превръщането снимката избледнява.
        var vyaren = new MagickColor("#E82E2E");

        var original = _procesor.Strip(new MemoryStream(fayl));
        var versiya = _procesor.CreateWebp(new MemoryStream(fayl), 400);

        using var naOriginala = new MagickImage(original.Bytes);
        using var naVersiyata = new MagickImage(versiya.Bytes);

        SashtiyatCvyat(vyaren, Cvyat(naOriginala, 30, 20));
        SashtiyatCvyat(vyaren, Cvyat(naVersiyata, 30, 20));

        // Профилът вече не е нужен и не бива да остава: втори път приложен,
        // той би изместил цветовете наново.
        Assert.Null(naOriginala.GetColorProfile());
    }

    [Fact]
    public void Cmyk_bez_profil_stava_srgb()
    {
        using var snimka = new MagickImage(new MagickColor("#C83232"), 60, 40);
        snimka.ColorSpace = ColorSpace.CMYK;

        var fayl = snimka.ToByteArray(MagickFormat.Jpeg);

        using (var predi = new MagickImage(fayl))
        {
            Assert.Equal(ColorSpace.CMYK, predi.ColorSpace);
            Assert.Null(predi.GetColorProfile());
        }

        using var sled = new MagickImage(_procesor.Strip(new MemoryStream(fayl)).Bytes);

        Assert.Equal(ColorSpace.sRGB, sled.ColorSpace);
        SashtiyatCvyat(new MagickColor("#C83232"), Cvyat(sled, 30, 20), otklonenie: 4);
    }

    // --- AVIF с маркер `mif1` (Д31) --------------------------------------------

    [Fact]
    public void Avif_s_mif1_ostava_avif()
    {
        var fayl = TestoviSnimki.AvifSMif1(64, 48, new MagickColor("#C83232"));

        Assert.Equal("image/avif", ImageSignatures.DetectContentType(fayl));

        var original = _procesor.Strip(new MemoryStream(fayl));

        Assert.Equal("image/avif", original.ContentType);
        Assert.Equal(".avif", original.Extension);
        Assert.Equal((64, 48), (original.Width, original.Height));

        // Самите байтове, не само обявеният тип.
        Assert.Equal("image/avif", ImageSignatures.DetectContentType(original.Bytes));
    }

    // --- HEIC (Р183) -----------------------------------------------------------

    [Fact]
    public void Heic_stava_izpraven_jpeg_bez_gps()
    {
        var fayl = Convert.FromBase64String(SnimkaHeicBase64);

        Assert.Equal("image/heic", ImageSignatures.DetectContentType(fayl));

        // Координатите наистина са във файла; без това тестът не доказва нищо.
        using (var predi = new MagickImage(fayl))
        {
            Assert.NotNull(predi.GetExifProfile()?.GetValue(ExifTag.GPSLatitudeRef));
        }

        var original = _procesor.Strip(new MemoryStream(fayl));

        Assert.Equal("image/jpeg", original.ContentType);
        Assert.Equal(".jpg", original.Extension);

        // Завъртането е и в контейнера, и в EXIF. Приложено два пъти, то би
        // върнало снимката легнала: 64 на 48.
        Assert.Equal((48, 64), (original.Width, original.Height));

        using var sled = new MagickImage(original.Bytes);

        Assert.Equal(MagickFormat.Jpeg, sled.Format);
        Assert.Equal((48u, 64u), (sled.Width, sled.Height));
        Assert.Null(sled.GetExifProfile());
    }

    [Fact]
    public void Heic_dava_i_versii()
    {
        var fayl = Convert.FromBase64String(SnimkaHeicBase64);

        var info = _procesor.ReadInfo(new MemoryStream(fayl));
        var versiya = _procesor.CreateWebp(new MemoryStream(fayl), 24);

        Assert.Equal("image/heic", info.ContentType);
        Assert.Equal(1, info.Frames);
        Assert.Equal((24, 32), (versiya.Width, versiya.Height));
        Assert.Equal("image/webp", versiya.ContentType);
    }

    // --- Профили, с които не всичко е наред ------------------------------------

    [Fact]
    public void Bez_profil_cvetat_ne_se_meni()
    {
        using var snimka = new MagickImage(new MagickColor("#C83232"), 60, 40);

        var original = _procesor.Strip(new MemoryStream(snimka.ToByteArray(MagickFormat.Png)));

        using var sled = new MagickImage(original.Bytes);

        SashtiyatCvyat(new MagickColor("#C83232"), Cvyat(sled, 30, 20), otklonenie: 0);
    }

    [Theory]
    [InlineData("boklyk")]
    [InlineData("otryazan")]
    [InlineData("cmyk")]
    public void Negoden_profil_ne_spira_kachvaneto(string kakav)
    {
        // Преди превръщането такава снимка се качваше: профилът просто се
        // изхвърляше. Сега той се чете, но не бива да може да я спре, нито да
        // ѝ сложи чужди цветове.
        byte[] profil = kakav switch
        {
            "boklyk" => [.. Enumerable.Range(0, 300).Select(i => (byte)i)],
            "otryazan" => ColorProfiles.AdobeRGB1998.ToByteArray()![..200],
            _ => ColorProfiles.USWebCoatedSWOP.ToByteArray()!,
        };

        var fayl = TestoviSnimki.JpegSProfil(new MagickColor("#C83232"), profil);

        var original = _procesor.Strip(new MemoryStream(fayl));

        using var sled = new MagickImage(original.Bytes);

        Assert.Equal(ColorSpace.sRGB, sled.ColorSpace);
        SashtiyatCvyat(new MagickColor("#C83232"), Cvyat(sled, 30, 20));
    }

    [Fact]
    public void Cmyk_s_profil_stava_srgb()
    {
        using var snimka = new MagickImage(new MagickColor("#C83232"), 60, 40);
        snimka.TransformColorSpace(ColorProfiles.SRGB, ColorProfiles.USWebCoatedSWOP);
        snimka.Quality = 100;

        var fayl = snimka.ToByteArray(MagickFormat.Jpeg);

        using (var predi = new MagickImage(fayl))
        {
            Assert.Equal(ColorSpace.CMYK, predi.ColorSpace);
            Assert.NotNull(predi.GetColorProfile());
        }

        using var sled = new MagickImage(_procesor.Strip(new MemoryStream(fayl)).Bytes);

        Assert.Equal(ColorSpace.sRGB, sled.ColorSpace);

        // Печатът не побира целия sRGB, затова цветът се връща почти същият.
        SashtiyatCvyat(new MagickColor("#C83232"), Cvyat(sled, 30, 20), otklonenie: 14);
    }

    [Theory]
    [InlineData(MagickFormat.Gif)]
    [InlineData(MagickFormat.WebP)]
    public void Profilat_vazhi_za_vsichki_kadri(MagickFormat format)
    {
        // GIF носи профила на всеки кадър. При анимиран WebP библиотеката не го
        // чете изобщо и без обхода цветовете биха се изместили тихо.
        var profil = ColorProfiles.AdobeRGB1998;
        var fayl = format == MagickFormat.Gif
            ? TestoviSnimki.Animatsiya(160, 107, format, profil: profil)
            : TestoviSnimki.WebpSProfil(
                TestoviSnimki.Animatsiya(160, 107, format), profil.ToByteArray()!);

        var original = _procesor.Strip(new MemoryStream(fayl));
        var versiya = _procesor.CreateWebp(new MemoryStream(fayl), 800, animated: true);
        var miniatyura = _procesor.CreateWebp(new MemoryStream(fayl), 160);

        foreach (var rezultat in new[] { original, versiya, miniatyura })
        {
            using var kadri = TestoviSnimki.Izravneni(rezultat.Bytes);

            Assert.All(kadri, kadar =>
                SashtiyatCvyat(new MagickColor("#E82E2E"), Cvyat(kadar, 100, 80), otklonenie: 3));
        }
    }

    // --- Версиите на анимация ----------------------------------------------------

    [Theory]
    [InlineData(MagickFormat.Gif)]
    [InlineData(MagickFormat.WebP)]
    public void Golyamata_versiya_se_dvizhi_a_malkata_ne(MagickFormat format)
    {
        var fayl = TestoviSnimki.Animatsiya(1000, 600, format);

        var golyama = _procesor.CreateWebp(new MemoryStream(fayl), 800, animated: true);
        var malka = _procesor.CreateWebp(new MemoryStream(fayl), 400);

        using var predi = TestoviSnimki.Izravneni(fayl);
        using var kadri = TestoviSnimki.Izravneni(golyama.Bytes);

        Assert.Equal(MagickFormat.WebP, new MagickImageInfo(golyama.Bytes).Format);
        Assert.Equal(3, kadri.Count);
        Assert.Equal(TestoviSnimki.Milisekundi(predi), TestoviSnimki.Milisekundi(kadri));
        Assert.Equal((800, 480), (golyama.Width, golyama.Height));

        // Кадрите на GIF са само разликата от предишния. Свити поотделно, те
        // биха излезли с различни размери и накъсано движение.
        Assert.All(kadri, kadar => Assert.Equal((800u, 480u), (kadar.Width, kadar.Height)));

        // Вторият кадър наистина е вторият: синият квадрат е на мястото си.
        Assert.True(Cvyat(kadri[1], 16, 16).B > 200);

        using var edin = new MagickImageCollection(malka.Bytes);

        Assert.Single(edin);
        Assert.Equal((400, 240), (malka.Width, malka.Height));
    }

    [Fact]
    public void Parviyat_kadar_e_na_tsyaloto_platno()
    {
        // Първият кадър може да е по-малък от платното. Взет направо, той би
        // дал миниатюра с друго съотношение от самата анимация.
        using var kadri = new MagickImageCollection
        {
            new MagickImage(MagickColors.Red, 100, 80)
            {
                Page = new MagickGeometry(50, 40, 300, 200),
                AnimationDelay = 10,
            },
            new MagickImage(MagickColors.Blue, 300, 200) { AnimationDelay = 10 },
        };

        var fayl = kadri.ToByteArray(MagickFormat.Gif);

        var info = _procesor.ReadInfo(new MemoryStream(fayl));
        var original = _procesor.Strip(new MemoryStream(fayl));
        var miniatyura = _procesor.CreateWebp(new MemoryStream(fayl), 150);

        Assert.Equal((300, 200, 2), (info.Width, info.Height, info.Frames));
        Assert.Equal((300, 200), (original.Width, original.Height));
        Assert.Equal((150, 100), (miniatyura.Width, miniatyura.Height));
    }

    [Fact]
    public void Animatsiya_bez_zagubi_ostava_tochna()
    {
        var fayl = TestoviSnimki.Animatsiya(160, 107, MagickFormat.WebP);

        var original = _procesor.Strip(new MemoryStream(fayl));

        using var predi = TestoviSnimki.Izravneni(fayl);
        using var sled = TestoviSnimki.Izravneni(original.Bytes);

        for (var i = 0; i < predi.Count; i++)
        {
            Assert.Equal(0, predi[i].Compare(sled[i], ErrorMetric.Absolute));
        }
    }

    // --- Заглавието на анимация --------------------------------------------------

    [Fact]
    public void Zaglavieto_kazva_platnoto_i_broya_kadri()
    {
        var gif = TestoviSnimki.Animatsiya(300, 200, MagickFormat.Gif);
        var webp = TestoviSnimki.Animatsiya(300, 200, MagickFormat.WebP);

        Assert.Equal(
            new ImageInfo(300, 200, "image/gif", 3),
            _procesor.ReadInfo(new MemoryStream(gif)));

        Assert.Equal(
            new ImageInfo(300, 200, "image/webp", 3),
            _procesor.ReadInfo(new MemoryStream(webp)));

        // Кадрите пак са 300×200; голямо е само платното.
        Assert.Equal(
            new ImageInfo(9000, 9000, "image/gif", 3),
            _procesor.ReadInfo(new MemoryStream(TestoviSnimki.SPlatno(gif, 9000, 9000))));
    }

    private static MagickColor Cvyat(IMagickImage<byte> snimka, int x, int y) =>
        new(snimka.GetPixels().GetPixel(x, y).ToColor()!);

    private static void SashtiyatCvyat(
        IMagickColor<byte> ochakvan,
        IMagickColor<byte> poluchen,
        int otklonenie = 2)
    {
        Assert.InRange(poluchen.R, ochakvan.R - otklonenie, ochakvan.R + otklonenie);
        Assert.InRange(poluchen.G, ochakvan.G - otklonenie, ochakvan.G + otklonenie);
        Assert.InRange(poluchen.B, ochakvan.B - otklonenie, ochakvan.B + otklonenie);
    }

    private static byte[] Snimka(uint shirochina, uint visochina, MagickFormat format)
    {
        using var snimka = new MagickImage(MagickColors.White, shirochina, visochina);

        snimka.Format = format;

        return snimka.ToByteArray();
    }
}
