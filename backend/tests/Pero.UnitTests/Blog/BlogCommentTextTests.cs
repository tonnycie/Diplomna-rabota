using Pero.Domain.Blog;

namespace Pero.UnitTests.Blog;

/// <summary>Тялото на коментара е чист текст (6.1): пази се написаното, без HTML.</summary>
public class BlogCommentTextTests
{
    [Theory]
    [InlineData("  Здравей  ", "Здравей")]
    [InlineData("\n\nЕдно\n\n", "Едно")]
    [InlineData("Едно\nдве", "Едно\nдве")]
    [InlineData("Едно\n\nдве", "Едно\n\nдве")]
    [InlineData("Едно\n\n\n\n\nдве", "Едно\n\nдве")]
    [InlineData("Едно\r\n\r\n\r\nдве", "Едно\n\nдве")]
    [InlineData("Едно\n  \n \n\nдве", "Едно\n\nдве")]
    [InlineData("Едно\rдве", "Едно\nдве")]
    public void Kraishtata_i_praznite_redove(string vhod, string ochakvano) =>
        Assert.Equal(ochakvano, BlogCommentText.Izchisti(vhod));

    /// <summary>HTML не се маха и не се тълкува: пази се буква по буква, а показването го екранира.</summary>
    [Fact]
    public void Html_ostava_kakto_e_napisan()
    {
        const string tekst = "<script>alert(1)</script> и <b>удебелено</b> & https://pero.bg";

        Assert.Equal(tekst, BlogCommentText.Izchisti(tekst));
    }

    [Fact]
    public void Nula_e_prazno() => Assert.Equal(string.Empty, BlogCommentText.Izchisti(null));

    [Theory]
    [InlineData(BlogCommentStatus.Spam, true)]
    [InlineData(BlogCommentStatus.Trashed, true)]
    [InlineData(BlogCommentStatus.Pending, false)]
    [InlineData(BlogCommentStatus.Approved, false)]
    public void Zavinagi_se_trie_samo_ot_spam_i_koshche(BlogCommentStatus sastoyanie, bool ochakvano) =>
        Assert.Equal(ochakvano, BlogCommentRules.MozheDaSeIztrie(sastoyanie));

    [Fact]
    public void Prichinata_za_propusnat_prehod()
    {
        Assert.Equal("Коментарът вече е одобрен.", BlogCommentRules.Otkaz(BlogCommentStatus.Approved, BlogCommentStatus.Approved));
        Assert.Equal("От „Спам“ коментарът се връща само в „Чакащ“.", BlogCommentRules.Otkaz(BlogCommentStatus.Spam, BlogCommentStatus.Approved));
        Assert.Equal("От „В кошчето“ коментарът се връща само в „Чакащ“.", BlogCommentRules.Otkaz(BlogCommentStatus.Trashed, BlogCommentStatus.Spam));
    }
}
