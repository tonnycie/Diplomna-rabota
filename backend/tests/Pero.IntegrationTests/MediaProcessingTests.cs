using ImageMagick;
using Microsoft.Extensions.Logging.Abstractions;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Media;
using Pero.Infrastructure.Media;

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

    private static byte[] Snimka(uint shirochina, uint visochina, MagickFormat format)
    {
        using var snimka = new MagickImage(MagickColors.White, shirochina, visochina);

        snimka.Format = format;

        return snimka.ToByteArray();
    }
}
