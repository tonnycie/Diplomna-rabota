using Pero.Domain.Blog;

namespace Pero.UnitTests.Blog;

/// <summary>Преходите на коментара: таблицата от 1.1, всичко друго е отказ.</summary>
public class BlogCommentRulesTests
{
    private static readonly (BlogCommentStatus Ot, BlogCommentStatus Kam)[] Pozvoleni =
    [
        (BlogCommentStatus.Pending, BlogCommentStatus.Approved),
        (BlogCommentStatus.Pending, BlogCommentStatus.Spam),
        (BlogCommentStatus.Pending, BlogCommentStatus.Trashed),
        (BlogCommentStatus.Approved, BlogCommentStatus.Pending),
        (BlogCommentStatus.Approved, BlogCommentStatus.Spam),
        (BlogCommentStatus.Approved, BlogCommentStatus.Trashed),
        (BlogCommentStatus.Spam, BlogCommentStatus.Pending),
        (BlogCommentStatus.Trashed, BlogCommentStatus.Pending),
    ];

    [Fact]
    public void Tochno_osemte_prehoda()
    {
        foreach (var ot in Enum.GetValues<BlogCommentStatus>())
        {
            foreach (var kam in Enum.GetValues<BlogCommentStatus>())
            {
                Assert.Equal(
                    Pozvoleni.Contains((ot, kam)),
                    BlogCommentRules.Mozhe(ot, kam));
            }
        }
    }

    [Fact]
    public void Sashtoto_sastoyanie_ne_e_prehod()
    {
        foreach (var sastoyanie in Enum.GetValues<BlogCommentStatus>())
        {
            Assert.False(BlogCommentRules.Mozhe(sastoyanie, sastoyanie));
        }
    }

    [Theory]
    [InlineData(BlogCommentStatus.Spam, BlogCommentStatus.Approved)]
    [InlineData(BlogCommentStatus.Trashed, BlogCommentStatus.Approved)]
    [InlineData(BlogCommentStatus.Spam, BlogCommentStatus.Trashed)]
    [InlineData(BlogCommentStatus.Trashed, BlogCommentStatus.Spam)]
    public void Ot_spam_i_koshche_samo_obratno_v_chakashti(BlogCommentStatus ot, BlogCommentStatus kam) =>
        Assert.False(BlogCommentRules.Mozhe(ot, kam));

    [Fact]
    public void Tekstat_na_otkaza_kazva_sastoyanieto()
    {
        Assert.Equal("Чакащ", BlogCommentRules.Ime(BlogCommentStatus.Pending));
        Assert.Equal("Одобрен", BlogCommentRules.Ime(BlogCommentStatus.Approved));
        Assert.Equal("Спам", BlogCommentRules.Ime(BlogCommentStatus.Spam));
        Assert.Equal("В кошчето", BlogCommentRules.Ime(BlogCommentStatus.Trashed));
    }
}
