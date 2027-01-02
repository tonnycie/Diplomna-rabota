using Pero.Domain.Blog;

namespace Pero.UnitTests.Blog;

/// <summary>„6 мин четене“: думите по 200 на минута, нагоре до цяла.</summary>
public class BlogReadingTests
{
    private static string Dumi(int broy) =>
        "<p>" + string.Join(' ', Enumerable.Repeat("дума", broy)) + "</p>";

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(200, 1)]
    [InlineData(201, 2)]
    [InlineData(400, 2)]
    [InlineData(1199, 6)]
    [InlineData(1200, 6)]
    [InlineData(1201, 7)]
    public void Po_200_na_minuta(int dumi, int minuti) =>
        Assert.Equal(minuti, BlogReading.Minuti(Dumi(dumi)));

    [Fact]
    public void Prazno_e_edna_minuta()
    {
        Assert.Equal(1, BlogReading.Minuti(null));
        Assert.Equal(1, BlogReading.Minuti(string.Empty));
    }

    /// <summary>Тирето и многоточието не са думи; етикетите не делят думата.</summary>
    [Fact]
    public void Broi_samo_dumite()
    {
        var html = "<p>ед<strong>но</strong> — две … три</p>" + Dumi(198);

        // „едно“, „две“, „три“ и 198: точно 201 — две минути.
        Assert.Equal(2, BlogReading.Minuti(html));
        Assert.Equal(201, BlogReading.Dumi(html));
    }
}
