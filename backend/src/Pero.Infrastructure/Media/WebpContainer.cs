using System.Buffers.Binary;

namespace Pero.Infrastructure.Media;

/// <summary>
/// Онова от контейнера на WebP, което библиотеката не дава за АНИМИРАН файл.
///
/// Magick.NET 15.1.1 чете кадрите на анимиран WebP, но нито казва, че файлът
/// има цветови профил, нито дали е записан без загуби. При обикновен WebP дава
/// и двете. Без профила цветовете се изместват тихо (Д30), затова двете неща се
/// четат оттук.
///
/// WebP е RIFF: дванайсет байта заглавие и после блокове от име (четири знака),
/// дължина (little-endian) и съдържание, допълнено до четен брой байтове.
/// </summary>
internal static class WebpContainer
{
    private const int NachaloNaBlokovete = 12;
    private const int GlavaNaBlok = 8;

    /// <summary>
    /// Колко са кадрите, без нито един да се прочете. Нула значи, че файлът не
    /// е анимация.
    /// </summary>
    public static int CountFrames(ReadOnlySpan<byte> fayl)
    {
        var broy = 0;

        for (var i = NachaloNaBlokovete; Blok(fayl, i, out var ime, out _, out var sledvasht); i = sledvasht)
        {
            if (ime.SequenceEqual("ANMF"u8))
            {
                broy++;
            }
        }

        return broy;
    }

    /// <summary>Вграденият цветови профил или null.</summary>
    public static byte[]? ColorProfile(ReadOnlySpan<byte> fayl)
    {
        for (var i = NachaloNaBlokovete; Blok(fayl, i, out var ime, out var sadarzhanie, out var sledvasht); i = sledvasht)
        {
            if (ime.SequenceEqual("ICCP"u8))
            {
                return sadarzhanie.ToArray();
            }
        }

        return null;
    }

    /// <summary>
    /// Дали има кадър, записан без загуби. Търси се навсякъде, а не само в
    /// блоковете: случайно съвпадение значи по-голям файл, а пропуснато би
    /// значело развалени цветове.
    /// </summary>
    public static bool HasLosslessFrame(ReadOnlySpan<byte> fayl) => fayl.IndexOf("VP8L"u8) >= 0;

    private static bool Blok(
        ReadOnlySpan<byte> fayl,
        int otmestvane,
        out ReadOnlySpan<byte> ime,
        out ReadOnlySpan<byte> sadarzhanie,
        out int sledvasht)
    {
        ime = default;
        sadarzhanie = default;
        sledvasht = 0;

        if (otmestvane + GlavaNaBlok > fayl.Length)
        {
            return false;
        }

        ime = fayl.Slice(otmestvane, 4);

        // Дължината идва от файла и не ѝ се вярва: блок, който твърди, че
        // излиза извън него, е краят на четенето.
        long dalzhina = BinaryPrimitives.ReadUInt32LittleEndian(fayl[(otmestvane + 4)..]);
        var nachalo = otmestvane + GlavaNaBlok;

        if (nachalo + dalzhina > fayl.Length)
        {
            return false;
        }

        sadarzhanie = fayl.Slice(nachalo, (int)dalzhina);
        sledvasht = nachalo + (int)(dalzhina + (dalzhina % 2));

        return true;
    }
}
