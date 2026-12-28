using Pero.Domain.Media;

namespace Pero.UnitTests.Media;

public class MediaDownloadNameTests
{
    [Theory]
    // HEIC се пази като JPEG: със старото разширение файлът не би се отворил.
    [InlineData("IMG_1.HEIC", "2026/12/a.jpg", "IMG_1.jpg")]
    [InlineData("IMG_1.heif", "2026/12/a.jpg", "IMG_1.jpg")]
    // `jpg` и `jpeg` са едно и също и името остава на човека.
    [InlineData("foto.jpeg", "2026/12/a.jpg", "foto.jpeg")]
    [InlineData("FOTO.JPG", "2026/12/a.jpg", "FOTO.JPG")]
    [InlineData("Гаранция.pdf", "2026/12/a.pdf", "Гаранция.pdf")]
    // DOCX влезе в приетите документи (Р226) и се пази, какъвто е.
    [InlineData("Инструкция.docx", "2026/12/a.docx", "Инструкция.docx")]
    [InlineData("ИНСТРУКЦИЯ.DOCX", "2026/12/a.docx", "ИНСТРУКЦИЯ.DOCX")]
    // „.40_REC“ прилича на разширение, но не е.
    [InlineData("26.12.2026_12.21.40_REC", "2026/12/a.png", "26.12.2026_12.21.40_REC.png")]
    // Преименуван файл: подписът казва какво е, не името (Р15).
    [InlineData("logo.png", "2026/12/a.webp", "logo.webp")]
    [InlineData("bez-ime", "2026/12/a.avif", "bez-ime.avif")]
    [InlineData("dvizhenie.v2.gif", "2026/12/a.gif", "dvizhenie.v2.gif")]
    // Само разширение, без име пред него: не остава празно.
    [InlineData(".heic", "2026/12/a.jpg", ".heic.jpg")]
    public void Razshirenieto_e_na_naistina_zapisaniya_fayl(
        string kachenoKato, string pat, string svalyaSeKato)
    {
        Assert.Equal(svalyaSeKato, MediaDownloadName.Za(kachenoKato, pat));
    }

    [Fact]
    public void Adresat_za_svalyane_e_do_originala()
    {
        var id = Guid.Parse("01a28472-5a7b-7fae-866a-9dcea982a19b");

        Assert.Equal($"/media/{id}/download", MediaUrls.ZaSvalyane(id));
    }
}
