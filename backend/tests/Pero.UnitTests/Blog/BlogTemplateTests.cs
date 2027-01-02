using Pero.Domain.Blog;

namespace Pero.UnitTests.Blog;

/// <summary>
/// Шаблонът на статията (довършване на блога, Етап 3; решение 2): „Стандартен“ и
/// „Широк“. Името в заявката се чете само в точния си вид — число и непознато са
/// отказ, а не тихо „стандартен“ (Д17).
/// </summary>
public class BlogTemplateTests
{
    [Theory]
    [InlineData("Standard", BlogTemplate.Standard)]
    [InlineData("Wide", BlogTemplate.Wide)]
    public void Poznatite_imena(string ime, BlogTemplate shablon) =>
        Assert.Equal(shablon, BlogTemplates.Razberi(ime));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("wide")]
    [InlineData("WIDE")]
    [InlineData("Narrow")]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData(" Wide")]
    public void Nepoznato_e_otkaz(string ime) => Assert.Null(BlogTemplates.Razberi(ime));

    [Fact]
    public void Lipsvasht_e_otkaz_za_razbora_a_stoynostta_po_podrazbirane_e_standarten()
    {
        Assert.Null(BlogTemplates.Razberi(null));
        Assert.Equal(BlogTemplate.Standard, new BlogPost().Template);
    }

    /// <summary>Пази се като низ; числото е за реда, както при статусите (Д16).</summary>
    [Fact]
    public void Redat_i_imenata()
    {
        Assert.Equal([0, 1], Enum.GetValues<BlogTemplate>().Select(shablon => (int)shablon));
        Assert.Equal(["Standard", "Wide"], BlogTemplates.Imena);
    }

    /// <summary>Лентата на блога я има само при стандартния (решение 2).</summary>
    [Fact]
    public void Lentata_e_samo_pri_standartniya()
    {
        Assert.True(BlogTemplates.SLenta(BlogTemplate.Standard));
        Assert.False(BlogTemplates.SLenta(BlogTemplate.Wide));
    }
}
