using Pero.Domain.Media;

namespace Pero.UnitTests.Media;

public class MediaVariantsTests
{
    [Fact]
    public void Vsyaka_versiya_ima_shirochina()
    {
        // Версия без широчина значи услуга, която я търси в таблицата, не я
        // намира и или пада, или мълчаливо прескача версията. Второто е
        // по-лошо: снимката изглежда качена, а една от версиите я няма.
        Assert.Equal(MediaVariants.All.Length, MediaVariants.ShirochinaPoVariant.Count);

        foreach (var variant in MediaVariants.All)
        {
            Assert.True(
                MediaVariants.ShirochinaPoVariant.ContainsKey(variant),
                $"Версията „{variant}“ няма широчина.");
        }
    }

    [Fact]
    public void Versiite_sa_podredeni_po_golemina()
    {
        // Миниатюрата трябва да е най-малката, увеличеният изглед —
        // най-голямият. Разместване не би счупило нищо веднага, но srcset
        // в браузъра би избирал грешната.
        var shirochini = MediaVariants.All
            .Select(variant => MediaVariants.ShirochinaPoVariant[variant])
            .ToArray();

        Assert.Equal(shirochini.OrderBy(shirochina => shirochina).ToArray(), shirochini);
    }

    [Theory]
    [InlineData(1600, 1200, 400, 400, 300)]
    [InlineData(1000, 1000, 160, 160, 160)]
    [InlineData(800, 600, 800, 800, 600)]
    public void Smalyavaneto_pazi_saotnoshenieto(
        int shirochina,
        int visochina,
        int tavan,
        int ochakvanaShirochina,
        int ochakvanaVisochina)
    {
        var (nova, novaVisochina) = MediaVariants.Smali(shirochina, visochina, tavan);

        Assert.Equal(ochakvanaShirochina, nova);
        Assert.Equal(ochakvanaVisochina, novaVisochina);
    }

    [Fact]
    public void Malka_snimka_ne_se_uvelichava()
    {
        // Снимка 300 пиксела широка, разтеглена до 1600, изглежда по-зле от
        // липсваща — и заема повече място от оригинала.
        var (shirochina, visochina) = MediaVariants.Smali(300, 200, 1600);

        Assert.Equal(300, shirochina);
        Assert.Equal(200, visochina);
    }

    [Fact]
    public void Panorama_ne_poluchava_nulava_visochina()
    {
        // 10000 на 3 пиксела, свито до 400: закръгляването дава 0,12 и
        // изображение с нулева височина не е изображение.
        var (shirochina, visochina) = MediaVariants.Smali(10_000, 3, 400);

        Assert.Equal(400, shirochina);
        Assert.Equal(1, visochina);
    }

    [Theory]
    [InlineData(0, 100, 400)]
    [InlineData(100, 0, 400)]
    [InlineData(-5, 100, 400)]
    [InlineData(100, 100, 0)]
    public void Nevalidni_razmeri_davat_izklyuchenie(int shirochina, int visochina, int tavan)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => MediaVariants.Smali(shirochina, visochina, tavan));
    }
}
