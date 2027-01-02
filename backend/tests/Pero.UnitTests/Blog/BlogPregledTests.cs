using Pero.Domain.Blog;

namespace Pero.UnitTests.Blog;

/// <summary>
/// Правилата, изнесени в Domain след прегледа на дифа: името в панела, написаното
/// име на коментатор, искания адрес, кое се вижда в магазина, видимият коментар в SQL.
/// </summary>
public class BlogPregledTests
{
    [Theory]
    [InlineData("Мария", "Делчева", "mdelcheva", "Мария Делчева")]
    [InlineData(null, null, "mdelcheva", "mdelcheva")]
    [InlineData(" ", "", "mdelcheva", "mdelcheva")]
    [InlineData(null, null, null, "")]
    public void Imeto_v_panela_e_palnoto_ili_potrebitelskoto(string? ime, string? familiya, string? potrebitelsko, string ochakvano) =>
        Assert.Equal(ochakvano, BlogAuthor.ImeVPanela(ime, familiya, potrebitelsko));

    [Theory]
    [InlineData("  Иван   Иванов ", "Иван Иванов")]
    [InlineData("Иван\tИванов\nПетров", "Иван Иванов Петров")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void Napisanoto_ime_e_bez_izlishnoto_byalo(string? vhod, string? ochakvano) =>
        Assert.Equal(ochakvano, CommentAuthor.OtZayavkata(vhod));

    [Fact]
    public void Napisanoto_ime_e_do_60_znaka()
    {
        var ime = CommentAuthor.OtZayavkata(new string('я', 70) + " " + "край");

        Assert.Equal(BlogLimits.CommentNameMax, ime!.Length);
    }

    [Theory]
    [InlineData(null, "Как се пълни писалка", "kak-se-palni-pisalka", true)]
    [InlineData("   ", "Как се пълни писалка", "kak-se-palni-pisalka", true)]
    [InlineData("Moy Adres", "Как се пълни писалка", "moy-adres", false)]
    public void Iskaniyat_adres_prazno_znachi_ot_zaglavieto(string? napisan, string zaglavie, string osnova, bool otImeto)
    {
        var iskan = BlogSlug.Iskan(napisan, zaglavie);

        Assert.Equal(osnova, iskan.Osnova);
        Assert.Equal(otImeto, iskan.OtImeto);
    }

    [Theory]
    [InlineData(BlogPostStatus.Published, true)]
    [InlineData(BlogPostStatus.Draft, true)]
    [InlineData(BlogPostStatus.PendingReview, false)]
    [InlineData(BlogPostStatus.Scheduled, false)]
    [InlineData(BlogPostStatus.Trashed, false)]
    public void V_magazina_se_otvarya_publikuvanata_i_chernovata(BlogPostStatus sastoyanie, bool ochakvano) =>
        Assert.Equal(ochakvano, BlogPostStatusRules.VMagazina(sastoyanie));

    /// <summary>Изразът за SQL казва същото като `Vidim` за всяко съчетание.</summary>
    [Fact]
    public void Izrazat_za_vidim_komentar_e_kato_pravilata()
    {
        var proveri = BlogCommentRules.VidimIzraz.Compile();

        foreach (var sastoyanie in Enum.GetValues<BlogCommentStatus>())
        {
            Assert.Equal(
                BlogCommentRules.Vidim(sastoyanie, null),
                proveri(new BlogComment { Status = sastoyanie }));

            foreach (var roditel in Enum.GetValues<BlogCommentStatus>())
            {
                var komentar = new BlogComment
                {
                    Status = sastoyanie,
                    ParentId = Guid.NewGuid(),
                    Parent = new BlogComment { Status = roditel },
                };

                Assert.Equal(BlogCommentRules.Vidim(sastoyanie, roditel), proveri(komentar));
            }
        }
    }
}
