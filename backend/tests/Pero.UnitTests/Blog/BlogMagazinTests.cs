using Pero.Domain.Blog;

namespace Pero.UnitTests.Blog;

/// <summary>
/// Правилата на блога в магазина (Етап 5): датата „Обновена“, името на автора,
/// броят на страница, видимият коментар.
/// </summary>
public class BlogMagazinTests
{
    // 28.10.2026, 10:00 в София: от 25.10 часовникът е зимен, UTC+2.
    private static readonly DateTimeOffset Publikuvana = new(2026, 10, 28, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Obnovena_se_pishe_samo_v_drug_den()
    {
        Assert.Null(BlogArticleDates.Obnovena(Publikuvana, null));
        Assert.Null(BlogArticleDates.Obnovena(Publikuvana, Publikuvana.AddHours(13)));
        Assert.Equal(Publikuvana.AddDays(5), BlogArticleDates.Obnovena(Publikuvana, Publikuvana.AddDays(5)));
    }

    /// <summary>
    /// Денят е по София, не по UTC: 23:30 UTC на 28-и е 01:30 на 29-и в България —
    /// друг ден, макар в UTC да е същият.
    /// </summary>
    [Fact]
    public void Denyat_e_po_Sofiya()
    {
        var kasno = new DateTimeOffset(2026, 10, 28, 23, 30, 0, TimeSpan.Zero);

        Assert.Equal(kasno, BlogArticleDates.Obnovena(Publikuvana, kasno));

        // 21:30 UTC на 28-и е 23:30 в София — същият ден.
        Assert.Null(BlogArticleDates.Obnovena(Publikuvana, new DateTimeOffset(2026, 10, 28, 21, 30, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void Obnovena_predi_publikuvaneto_ne_se_pishe()
    {
        Assert.Null(BlogArticleDates.Obnovena(Publikuvana, Publikuvana.AddDays(-3)));
    }

    [Theory]
    [InlineData("Мария", "Делчева", "Мария Делчева")]
    [InlineData("  Мария ", null, "Мария")]
    [InlineData(null, "Делчева", "Делчева")]
    [InlineData(null, null, "Перо")]
    [InlineData(" ", "  ", "Перо")]
    public void Avtorat_e_palnoto_ime_ili_magazinat(string? ime, string? familiya, string ochakvano) =>
        Assert.Equal(ochakvano, BlogAuthor.ImeVMagazina(ime, familiya, "Перо"));

    [Theory]
    [InlineData(6, true)]
    [InlineData(12, true)]
    [InlineData(24, true)]
    [InlineData(0, false)]
    [InlineData(7, false)]
    [InlineData(48, false)]
    public void Broyat_na_stranica_e_6_12_ili_24(int broy, bool ochakvano) =>
        Assert.Equal(ochakvano, BlogLimits.ListPageSizes.Contains(broy));

    [Fact]
    public void Po_podrazbirane_sa_6() => Assert.Equal(6, BlogLimits.ListPageSizeDefault);

    [Theory]
    [InlineData(BlogCommentStatus.Approved, null, true)]
    [InlineData(BlogCommentStatus.Approved, BlogCommentStatus.Approved, true)]
    [InlineData(BlogCommentStatus.Approved, BlogCommentStatus.Pending, false)]
    [InlineData(BlogCommentStatus.Approved, BlogCommentStatus.Spam, false)]
    [InlineData(BlogCommentStatus.Approved, BlogCommentStatus.Trashed, false)]
    [InlineData(BlogCommentStatus.Pending, null, false)]
    [InlineData(BlogCommentStatus.Spam, null, false)]
    [InlineData(BlogCommentStatus.Trashed, BlogCommentStatus.Approved, false)]
    public void Vidim_e_odobreniyat_pod_vidim_roditel(
        BlogCommentStatus sastoyanie,
        BlogCommentStatus? roditel,
        bool ochakvano) =>
        Assert.Equal(ochakvano, BlogCommentRules.Vidim(sastoyanie, roditel));
}
