using Pero.Domain.Media;

namespace Pero.UnitTests.Media;

public class MediaPathsTests
{
    private static readonly Guid Id = Guid.Parse("01932f4c-1234-7abc-8def-0123456789ab");

    private static readonly DateTimeOffset Kogato =
        new(2026, 12, 6, 14, 30, 0, TimeSpan.FromHours(2));

    [Fact]
    public void Originalat_e_v_papka_po_godina_i_mesec()
    {
        var pat = MediaPaths.ForOriginal(Id, Kogato, ".jpg");

        Assert.Equal("2026/12/01932f4c12347abc8def0123456789ab.jpg", pat);
    }

    [Fact]
    public void Versiyata_nosi_imeto_na_varianta()
    {
        var pat = MediaPaths.ForRendition(Id, Kogato, MediaVariants.Card, "webp");

        Assert.EndsWith("-card.webp", pat);
        Assert.StartsWith("2026/12/", pat);
    }

    [Fact]
    public void Razshirenieto_moze_i_bez_tochka()
    {
        Assert.Equal(
            MediaPaths.ForOriginal(Id, Kogato, ".png"),
            MediaPaths.ForOriginal(Id, Kogato, "png"));
    }

    [Fact]
    public void Razshirenieto_se_smalyava()
    {
        Assert.EndsWith(".jpg", MediaPaths.ForOriginal(Id, Kogato, ".JPG"));
    }

    [Fact]
    public void Sobstveniyat_format_minava_proverkata()
    {
        // Каквото този клас строи, същият клас трябва да приема — иначе
        // записът минава, а четенето пада.
        Assert.True(MediaPaths.IsSafe(MediaPaths.ForOriginal(Id, Kogato, ".jpg")));

        foreach (var variant in MediaVariants.All)
        {
            Assert.True(MediaPaths.IsSafe(MediaPaths.ForRendition(Id, Kogato, variant, "webp")));
        }
    }

    [Theory]
    // Излизане от папката, в няколкото му обичайни вида.
    [InlineData("../../../etc/passwd")]
    [InlineData("2026/12/../../../secrets.txt")]
    [InlineData("2026/12/..%2f..%2fsecrets.txt")]
    [InlineData("....//....//secrets.txt")]
    // Абсолютни пътища и мрежови споделяния.
    [InlineData("/etc/passwd")]
    [InlineData("C:/Windows/win.ini")]
    [InlineData("\\\\server\\share\\fayl.jpg")]
    // Обратна наклонена вместо права.
    [InlineData("2026\\12\\01932f4c12347abc8def0123456789ab.jpg")]
    // Правилен формат, но с неща, които този клас никога не строи.
    [InlineData("2026/13/01932f4c12347abc8def0123456789ab.jpg")]
    [InlineData("2026/00/01932f4c12347abc8def0123456789ab.jpg")]
    [InlineData("26/12/01932f4c12347abc8def0123456789ab.jpg")]
    [InlineData("2026/12/NEHEKSADECIMALNO.jpg")]
    [InlineData("2026/12/01932f4c12347abc8def0123456789ab")]
    [InlineData("2026/12/01932f4c12347abc8def0123456789ab.exe.jpg")]
    [InlineData("")]
    public void Chuzhd_pat_ne_minava(string pat)
    {
        Assert.False(MediaPaths.IsSafe(pat), $"Пътят „{pat}“ мина проверката, а не бива.");
    }

    [Fact]
    public void Nulev_pat_ne_minava()
    {
        Assert.False(MediaPaths.IsSafe(null));
    }
}
