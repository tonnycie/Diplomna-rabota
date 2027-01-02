using Pero.Domain.Blog;

namespace Pero.UnitTests.Blog;

/// <summary>Наставката на зает адрес, направен от заглавието (решение 9).</summary>
public class BlogSlugTests
{
    [Theory]
    [InlineData("kak-se-izbira-pero", 2, "kak-se-izbira-pero-2")]
    [InlineData("kak-se-izbira-pero", 3, "kak-se-izbira-pero-3")]
    [InlineData("pero", 10, "pero-10")]
    public void Naslaga_nastavkata(string osnova, int nomer, string ochakvano) =>
        Assert.Equal(ochakvano, BlogSlug.SNastavka(osnova, nomer));

    [Fact]
    public void Ne_minava_200_znaka()
    {
        var osnova = new string('a', 200);

        var sNastavka = BlogSlug.SNastavka(osnova, 2);

        Assert.Equal(200, sNastavka.Length);
        Assert.EndsWith("a-2", sNastavka, StringComparison.Ordinal);
    }

    [Fact]
    public void Ne_ostavya_tire_predi_nastavkata()
    {
        // 197 букви, тире и две букви: отрязано до 198, остава тире накрая.
        var osnova = new string('a', 197) + "-bb";

        var sNastavka = BlogSlug.SNastavka(osnova, 2);

        Assert.Equal(new string('a', 197) + "-2", sNastavka);
        Assert.DoesNotContain("--", sNastavka, StringComparison.Ordinal);
    }

    [Fact]
    public void Dvucifrenata_nastavka_sashto_vliza()
    {
        var sNastavka = BlogSlug.SNastavka(new string('b', 200), 12);

        Assert.Equal(200, sNastavka.Length);
        Assert.EndsWith("b-12", sNastavka, StringComparison.Ordinal);
    }

    [Fact]
    public void Parviyat_nomer_e_samata_osnova() =>
        Assert.Equal("pero", BlogSlug.SNastavka("pero", 1));
}
