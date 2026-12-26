using System.Text;
using ImageMagick;

namespace Pero.IntegrationTests.Infrastructure;

/// <summary>
/// Образци на файлове за тестовете на медията, които не се правят с едно
/// извикване: анимации, снимка с маркер `mif1`, WebP с цветови профил.
/// </summary>
public static class TestoviSnimki
{
    /// <summary>Времената на трите кадъра, в стотни от секундата.</summary>
    public static readonly uint[] Vremena = [10, 20, 30];

    /// <summary>Колко пъти се повтаря анимацията.</summary>
    public const uint Povtoreniya = 3;

    /// <summary>
    /// Анимация с три кадъра. Мени се само квадрат от двайсет пиксела, затова
    /// в GIF вторият и третият кадър са само разликата от предишния: точно
    /// такъв файл излиза от истинските програми и точно той се чупи, когато
    /// кадрите се свиват поотделно.
    /// </summary>
    /// <param name="ton">Прави файла различен, за да не го върне повторното качване.</param>
    public static byte[] Animatsiya(
        uint shirochina,
        uint visochina,
        MagickFormat format,
        byte ton = 50,
        IColorProfile? profil = null)
    {
        using var kadri = new MagickImageCollection();

        for (var i = 0; i < Vremena.Length; i++)
        {
            var kadar = new MagickImage(new MagickColor(200, 50, ton), shirochina, visochina);

            if (i > 0)
            {
                using var kvadrat = new MagickImage(
                    i == 1 ? MagickColors.Blue : MagickColors.Lime, 20, 20);

                kadar.Composite(kvadrat, 10 * i, 10, CompositeOperator.Over);
            }

            if (profil is not null)
            {
                kadar.SetProfile(profil);
            }

            kadar.AnimationDelay = Vremena[i];
            kadar.AnimationTicksPerSecond = 100;
            kadar.AnimationIterations = Povtoreniya;
            kadar.Quality = 100;

            kadri.Add(kadar);
        }

        if (format == MagickFormat.Gif)
        {
            kadri.OptimizePlus();
        }

        return kadri.ToByteArray(format);
    }

    /// <summary>
    /// GIF, на който в заглавието е записано друго платно. Файлът остава
    /// малък, но всеки изравнен кадър би заел цялото платно в паметта.
    /// </summary>
    public static byte[] SPlatno(byte[] gif, ushort shirochina, ushort visochina)
    {
        var kopie = gif.ToArray();

        BitConverter.GetBytes(shirochina).CopyTo(kopie, 6);
        BitConverter.GetBytes(visochina).CopyTo(kopie, 8);

        return kopie;
    }

    /// <summary>
    /// AVIF, на който основната марка е `mif1`, а `avif` стои сред
    /// съвместимите. Такива са файловете на част от програмите.
    /// </summary>
    public static byte[] AvifSMif1(uint shirochina, uint visochina, MagickColor cvyat)
    {
        using var snimka = new MagickImage(cvyat, shirochina, visochina);

        var baytove = snimka.ToByteArray(MagickFormat.Avif);

        "mif1"u8.CopyTo(baytove.AsSpan(8));

        // Ако библиотеката спре да пише `avif` сред съвместимите марки,
        // пробата вече не е това, което казва името ѝ.
        var dalzhina = (baytove[2] << 8) | baytove[3];

        Assert.Contains("avif", Encoding.ASCII.GetString(baytove, 16, dalzhina - 16));

        return baytove;
    }

    /// <summary>
    /// Анимиран WebP с вграден профил. Библиотеката не го записва сама, затова
    /// блокът `ICCP` се вмъква на ръка след заглавието `VP8X`.
    /// </summary>
    public static byte[] WebpSProfil(byte[] animiranWebp, byte[] profil)
    {
        const int krayNaVp8x = 30;
        const byte flagProfil = 0x20;

        Assert.Equal("VP8X", Encoding.ASCII.GetString(animiranWebp, 12, 4));

        var rezultat = new List<byte>(animiranWebp[..krayNaVp8x]);
        rezultat[20] |= flagProfil;

        rezultat.AddRange("ICCP"u8);
        rezultat.AddRange(BitConverter.GetBytes(profil.Length));
        rezultat.AddRange(profil);

        if (profil.Length % 2 == 1)
        {
            rezultat.Add(0);
        }

        rezultat.AddRange(animiranWebp[krayNaVp8x..]);

        var gotov = rezultat.ToArray();
        BitConverter.GetBytes(gotov.Length - 8).CopyTo(gotov, 4);

        return gotov;
    }

    /// <summary>
    /// JPEG с вграден точно този профил, дори когато той не е валиден. Блок в
    /// JPEG побира до 64 KB, затова голям профил се реже на номерирани части.
    /// </summary>
    public static byte[] JpegSProfil(MagickColor cvyat, byte[] profil)
    {
        using var snimka = new MagickImage(cvyat, 60, 40) { Quality = 100 };

        var jpeg = snimka.ToByteArray(MagickFormat.Jpeg);
        var chasti = profil.Chunk(65_000).ToArray();
        var rezultat = new List<byte>(jpeg[..2]);

        for (var i = 0; i < chasti.Length; i++)
        {
            var dalzhina = 2 + 14 + chasti[i].Length;

            rezultat.AddRange([0xFF, 0xE2, (byte)(dalzhina >> 8), (byte)dalzhina]);
            rezultat.AddRange("ICC_PROFILE\0"u8);
            rezultat.AddRange([(byte)(i + 1), (byte)chasti.Length]);
            rezultat.AddRange(chasti[i]);
        }

        rezultat.AddRange(jpeg[2..]);

        return [.. rezultat];
    }

    /// <summary>Кадрите, изравнени до платното. Без това верен WebP изглежда счупен.</summary>
    public static MagickImageCollection Izravneni(byte[] fayl)
    {
        var kadri = new MagickImageCollection(fayl);

        kadri.Coalesce();

        return kadri;
    }

    /// <summary>Времената в милисекунди: GIF брои в стотни, а WebP в хилядни.</summary>
    public static double[] Milisekundi(MagickImageCollection kadri) =>
        [.. kadri.Select(kadar =>
            kadar.AnimationDelay * 1000.0 / kadar.AnimationTicksPerSecond)];
}
