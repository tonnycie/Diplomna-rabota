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

    [Theory]
    [InlineData(2000, new[] { "thumb", "card", "gallery", "zoom" })]
    [InlineData(801, new[] { "thumb", "card", "gallery", "zoom" })]
    [InlineData(800, new[] { "thumb", "card", "gallery" })]
    [InlineData(400, new[] { "thumb", "card" })]
    [InlineData(160, new[] { "thumb" })]
    public void Versii_se_pravyat_dokato_nyakoya_pokrie_shirinata(int shirochina, string[] ochakvani)
    {
        Assert.Equal(ochakvani, MediaVariants.For(shirochina, animated: false));
    }

    [Theory]
    [InlineData(2000, new[] { "thumb", "card", "gallery", "zoom" })]
    [InlineData(300, new[] { "thumb", "card", "gallery" })]
    // И тук `card` се прави: без нея резервната версия за `/card` би била
    // анимираната `gallery`, а плочките в списък не бива да мърдат (Р184).
    [InlineData(100, new[] { "thumb", "card", "gallery" })]
    public void Animiraniyat_fayl_vinagi_ima_gallery(int shirochina, string[] ochakvani)
    {
        Assert.Equal(ochakvani, MediaVariants.For(shirochina, animated: true));
    }

    [Fact]
    public void Dvizhat_se_samo_golemite_versii()
    {
        Assert.Equal(
            new[] { "gallery", "zoom" },
            MediaVariants.All.Where(MediaVariants.IsAnimated).ToArray());
    }

    [Theory]
    // Последната по РЕДА на `All`, както и да са подадени.
    [InlineData(new[] { "gallery", "thumb", "card" }, "gallery")]
    [InlineData(new[] { "card", "thumb" }, "card")]
    [InlineData(new[] { "thumb" }, "thumb")]
    [InlineData(new string[0], null)]
    // Непознато име в базата не участва.
    [InlineData(new[] { "ogromna", "thumb" }, "thumb")]
    public void Rezervnata_versiya_e_poslednata_napravena(string[] napraveni, string? ochakvana)
    {
        Assert.Equal(ochakvana, MediaVariants.Fallback(napraveni));
    }
}
