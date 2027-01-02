using Pero.Domain.Blog;

namespace Pero.UnitTests.Blog;

/// <summary>Стойността на `data-video` (1.3): сайт и ид, нищо друго.</summary>
public class BlogVideoTests
{
    [Theory]
    [InlineData("youtube:dQw4w9WgXcQ", "youtube", "dQw4w9WgXcQ")]
    [InlineData("youtube:a-b_c1234XY", "youtube", "a-b_c1234XY")]
    [InlineData("vimeo:123456", "vimeo", "123456")]
    [InlineData("vimeo:123456789012", "vimeo", "123456789012")]
    public void Poznatite(string stoynost, string sayt, string id)
    {
        var video = BlogVideo.Razberi(stoynost);

        Assert.NotNull(video);
        Assert.Equal(sayt, video.Value.Sayt);
        Assert.Equal(id, video.Value.Id);
    }

    [Theory]
    [InlineData("youtube:dQw4w9WgXc")]
    [InlineData("youtube:dQw4w9WgXcQQ")]
    [InlineData("youtube:dQw4w9WgX!Q")]
    [InlineData("youtube:")]
    [InlineData("YouTube:dQw4w9WgXcQ")]
    [InlineData("vimeo:12345")]
    [InlineData("vimeo:1234567890123")]
    [InlineData("vimeo:12345a")]
    [InlineData("dailymotion:x7tgad0")]
    [InlineData(" youtube:dQw4w9WgXcQ")]
    [InlineData("")]
    [InlineData(null)]
    public void Vsichko_drugo_pada(string? stoynost) =>
        Assert.Null(BlogVideo.Razberi(stoynost));

    [Fact]
    public void Adresat_za_gledane_na_sayta()
    {
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", BlogVideo.NaSayta("youtube", "dQw4w9WgXcQ"));
        Assert.Equal("https://vimeo.com/76979871", BlogVideo.NaSayta("vimeo", "76979871"));
    }
}
