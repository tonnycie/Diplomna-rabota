using Pero.Domain.Media;

namespace Pero.UnitTests.Media;

public class ImageSignaturesTests
{
    [Fact]
    public void Razpoznava_jpeg()
    {
        byte[] nachalo = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];

        Assert.Equal("image/jpeg", ImageSignatures.DetectContentType(nachalo));
    }

    [Fact]
    public void Razpoznava_png()
    {
        byte[] nachalo = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];

        Assert.Equal("image/png", ImageSignatures.DetectContentType(nachalo));
    }

    [Fact]
    public void Razpoznava_gif()
    {
        var nachalo = "GIF89a"u8.ToArray();

        Assert.Equal("image/gif", ImageSignatures.DetectContentType(nachalo));
    }

    [Fact]
    public void Razpoznava_webp()
    {
        // RIFF контейнер: четири байта „RIFF“, четири с дължината, после
        // марката „WEBP“ на отместване осем.
        var nachalo = new List<byte>();
        nachalo.AddRange("RIFF"u8);
        nachalo.AddRange([0x24, 0x00, 0x00, 0x00]);
        nachalo.AddRange("WEBP"u8);

        Assert.Equal("image/webp", ImageSignatures.DetectContentType(nachalo.ToArray()));
    }

    [Fact]
    public void Razpoznava_avif()
    {
        var nachalo = new List<byte>();
        nachalo.AddRange([0x00, 0x00, 0x00, 0x20]);
        nachalo.AddRange("ftyp"u8);
        nachalo.AddRange("avif"u8);

        Assert.Equal("image/avif", ImageSignatures.DetectContentType(nachalo.ToArray()));
    }

    [Fact]
    public void Riff_bez_webp_marka_ne_e_izobrazhenie()
    {
        // WAV файлът също е RIFF контейнер. Проверка само на първите четири
        // байта би го приела за снимка.
        var nachalo = new List<byte>();
        nachalo.AddRange("RIFF"u8);
        nachalo.AddRange([0x24, 0x00, 0x00, 0x00]);
        nachalo.AddRange("WAVE"u8);

        Assert.Null(ImageSignatures.DetectContentType(nachalo.ToArray()));
    }

    [Fact]
    public void Exe_pod_imeto_na_snimka_ne_minava()
    {
        // Критерий 4 от готовността на етапа. Windows изпълнимият файл започва
        // с „MZ“. Преименуван на `.jpg`, той пристига с разширение `.jpg` и
        // `Content-Type: image/jpeg` — браузърът просто поглежда името.
        byte[] exe = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00];

        Assert.Null(ImageSignatures.DetectContentType(exe));
    }

    [Fact]
    public void Svg_ne_minava()
    {
        // SVG е XML и може да носи скриптове. Отдаден с правилния тип, той се
        // изпълнява в браузъра на посетителя — затова не е сред приетите.
        var nachalo = "<svg xmlns=\"http"u8.ToArray();

        Assert.Null(ImageSignatures.DetectContentType(nachalo));
    }

    [Fact]
    public void Prazno_i_kratko_nachalo_ne_padat()
    {
        // Файл от два байта не бива да счупи разпознаването с излизане
        // извън границите.
        Assert.Null(ImageSignatures.DetectContentType([]));
        Assert.Null(ImageSignatures.DetectContentType([0xFF]));
        Assert.Null(ImageSignatures.DetectContentType([0xFF, 0xD8]));
    }

    [Fact]
    public void Razshireniyata_pokrivat_vsichki_razpoznavani_tipove()
    {
        // Тип, който се разпознава, но няма разширение, значи файл без име.
        foreach (var tip in ImageSignatures.Supported)
        {
            Assert.NotNull(ImageSignatures.ExtensionFor(tip));
            Assert.StartsWith(".", ImageSignatures.ExtensionFor(tip));
        }
    }

    [Fact]
    public void Nepriet_tip_nyama_razshirenie()
    {
        Assert.Null(ImageSignatures.ExtensionFor("image/tiff"));
        Assert.Null(ImageSignatures.ExtensionFor("image/svg+xml"));
        Assert.False(ImageSignatures.IsSupported("application/pdf"));
    }
}
