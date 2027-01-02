using Pero.Domain.Blog;

namespace Pero.UnitTests.Blog;

/// <summary>
/// Кога адресът на статия казва „беше тук и е свалена“ (410), а не „няма такъв
/// адрес“ (404). Огледало на `ProductStatusRules`, без скритото и изчерпаното.
/// </summary>
public class BlogPostStatusRulesTests
{
    private static readonly DateTimeOffset Publikuvana =
        new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(BlogPostStatus.Draft, false)]
    [InlineData(BlogPostStatus.Published, false)]
    [InlineData(BlogPostStatus.Trashed, true)]
    [InlineData(BlogPostStatus.PendingReview, true)]
    [InlineData(BlogPostStatus.Scheduled, true)]
    public void S_data_na_publikuvane(BlogPostStatus sastoyanie, bool svalena) =>
        Assert.Equal(svalena, BlogPostStatusRules.IsWithdrawn(sastoyanie, Publikuvana));

    /// <summary>Никога непубликуваната никой отвън не е виждал: тя е 404.</summary>
    [Theory]
    [InlineData(BlogPostStatus.Draft)]
    [InlineData(BlogPostStatus.Published)]
    [InlineData(BlogPostStatus.Trashed)]
    [InlineData(BlogPostStatus.PendingReview)]
    [InlineData(BlogPostStatus.Scheduled)]
    public void Bez_data_na_publikuvane_nikoga(BlogPostStatus sastoyanie) =>
        Assert.False(BlogPostStatusRules.IsWithdrawn(sastoyanie, null));

    /// <summary>Ново състояние се добавя най-отзад (Д16): дневникът пише числото.</summary>
    [Fact]
    public void Sastoyaniyata_sa_v_reda_si()
    {
        Assert.Equal(
            [0, 1, 2, 3, 4, 5],
            Enum.GetValues<BlogPostStatus>().Select(sastoyanie => (int)sastoyanie));
        Assert.Equal(2, (int)BlogPostStatus.Trashed);
        Assert.Equal(4, (int)BlogPostStatus.Scheduled);
        Assert.Equal(5, (int)BlogPostStatus.Private);
    }

    /// <summary>
    /// „Лична“ (довършване, 2.2): за адреса е като очакващата преглед — 410, ако
    /// някога е била публикувана, иначе 404.
    /// </summary>
    [Fact]
    public void Lichnata_e_svalena_samo_ako_e_bila_publikuvana()
    {
        Assert.True(BlogPostStatusRules.IsWithdrawn(BlogPostStatus.Private, Publikuvana));
        Assert.False(BlogPostStatusRules.IsWithdrawn(BlogPostStatus.Private, null));
    }

    /// <summary>Личната не се отваря в магазина (решение 1), за разлика от черновата.</summary>
    [Fact]
    public void Lichnata_ne_se_otvarya_v_magazina()
    {
        Assert.False(BlogPostStatusRules.VMagazina(BlogPostStatus.Private));
        Assert.True(BlogPostStatusRules.VMagazina(BlogPostStatus.Draft));
        Assert.True(BlogPostStatusRules.VMagazina(BlogPostStatus.Published));
    }
}
