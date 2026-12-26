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

    [Theory]
    // Обикновените файлове: основната марка казва всичко.
    [InlineData("image/avif", "avif", "avif", "mif1", "miaf")]
    [InlineData("image/avif", "avis", "msf1", "miaf")]
    [InlineData("image/heic", "heic", "mif1", "heic")]
    [InlineData("image/heic", "heix", "mif1")]
    [InlineData("image/heic", "heim", "mif1")]
    [InlineData("image/heic", "heis", "mif1")]
    // `mif1` значи само „снимка в този контейнер“. Кодирането е сред
    // съвместимите марки, където и да стои (Д31).
    [InlineData("image/avif", "mif1", "mif1", "avif", "miaf")]
    [InlineData("image/avif", "mif1", "miaf", "MA1B", "avif")]
    [InlineData("image/heic", "mif1", "heic")]
    // И двете: решава AVIF, защото той се показва от браузърите.
    [InlineData("image/avif", "mif1", "heic", "avif")]
    // Нищо, което да казва кодирането.
    [InlineData(null, "mif1")]
    [InlineData(null, "mif1", "miaf", "msf1")]
    // Видео в същия контейнер.
    [InlineData(null, "isom", "isom", "iso2", "avc1", "mp41")]
    [InlineData(null, "mp42", "mp42", "isom")]
    [InlineData(null, "qt  ", "qt  ")]
    public void Ftyp_se_poznava_po_vsichki_marki(
        string? ochakvan, string osnovna, params string[] savmestimi)
    {
        Assert.Equal(ochakvan, ImageSignatures.DetectContentType(Ftyp(osnovna, savmestimi)));
    }

    [Fact]
    public void Marka_izvan_nachalnata_kutiya_ne_se_broi()
    {
        // Кутията свършва след `mif1`. „avif“ по-навътре е съдържание на
        // файла, не марка: търсене навсякъде би приело и чужди файлове.
        byte[] fayl = [.. Ftyp("mif1", "mif1"), .. "avifavifheicheic"u8];

        Assert.Null(ImageSignatures.DetectContentType(fayl));
    }

    [Fact]
    public void Marka_se_chete_samo_na_svoeto_myasto()
    {
        // „avif“, разцепен между две съседни марки, не е марка.
        Assert.Null(ImageSignatures.DetectContentType(Ftyp("mif1", "xxav", "ifxx")));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(1u)]
    [InlineData(7u)]
    [InlineData(17u)]
    [InlineData(0x7FFFFFFFu)]
    [InlineData(0xFFFFFFFFu)]
    public void Nevyarna_dalzhina_na_kutiyata_ne_hvarlya(uint dalzhina)
    {
        // Дължината идва от файла, тоест от качващия. Тук е важно само, че
        // четенето не излиза от масива.
        var fayl = Ftyp("mif1", "heic");
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(fayl, dalzhina);

        Assert.Null(Record.Exception(() => ImageSignatures.DetectContentType(fayl)));
    }

    [Fact]
    public void Otryazan_fayl_ne_hvarlya()
    {
        var tsyal = Ftyp("mif1", "miaf", "avif");

        for (var broy = 0; broy < tsyal.Length; broy++)
        {
            // Отрязан по средата на марката, файлът няма какво да каже.
            Assert.Null(ImageSignatures.DetectContentType(tsyal.AsSpan(0, broy)));
        }

        Assert.Equal("image/avif", ImageSignatures.DetectContentType(tsyal));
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

    [Theory]
    [MemberData(nameof(NeprietiFormati))]
    public void Drugite_formati_ne_minavat(string kakvo, byte[] nachalo)
    {
        Assert.True(
            ImageSignatures.DetectContentType(nachalo) is null,
            $"{kakvo} мина за снимка, а не бива.");
    }

    public static TheoryData<string, byte[]> NeprietiFormati => new()
    {
        { "BMP", [.. "BM"u8, 0x3A, 0, 0, 0, 0, 0, 0, 0, 0x36, 0, 0, 0] },
        { "TIFF (little-endian)", [0x49, 0x49, 0x2A, 0x00, 0x08, 0, 0, 0, 0, 0, 0, 0] },
        { "TIFF (big-endian)", [0x4D, 0x4D, 0x00, 0x2A, 0, 0, 0, 0x08, 0, 0, 0, 0] },
        // Word, Excel и USDZ са ZIP архиви.
        { "ZIP", [0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x06, 0x00, 0x08, 0, 0, 0] },
        { "GLB", [.. "glTF"u8, 2, 0, 0, 0, 0, 1, 0, 0] },
        { "WebM", [0x1A, 0x45, 0xDF, 0xA3, 0x01, 0, 0, 0, 0, 0, 0, 0x1F] },
        { "PDF", [.. "%PDF-1.7\n%"u8, 0xE2, 0xE3, 0xCF, 0xD3] },
    };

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

    /// <summary>
    /// Начална кутия `ftyp`: дължина (big-endian), „ftyp“, основна марка,
    /// версия и съвместимите марки по четири байта.
    /// </summary>
    private static byte[] Ftyp(string osnovna, params string[] savmestimi)
    {
        var dalzhina = 16 + (4 * savmestimi.Length);

        return
        [
            0, 0, (byte)(dalzhina >> 8), (byte)dalzhina,
            .. "ftyp"u8,
            .. System.Text.Encoding.ASCII.GetBytes(osnovna),
            0, 0, 0, 0,
            .. savmestimi.SelectMany(System.Text.Encoding.ASCII.GetBytes),
        ];
    }
}
