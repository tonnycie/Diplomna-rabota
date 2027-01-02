using Pero.Domain.Blog;

namespace Pero.UnitTests.Blog;

/// <summary>
/// Името над коментара (решение 14): собственото и буквата на фамилията.
/// Потребителското име и имейлът никога не се ползват.
/// </summary>
public class CommentAuthorTests
{
    [Theory]
    [InlineData("Мария", "Петрова", "Мария П.")]
    [InlineData("  Мария ", " петрова", "Мария П.")]
    [InlineData("Иван", "Иванов-Петров", "Иван И.")]
    [InlineData("Maria", "ivanova", "Maria I.")]
    public void Sobstveno_i_familiya(string? ime, string? familiya, string ochakvano) =>
        Assert.Equal(ochakvano, CommentAuthor.Ime(ime, familiya));

    [Theory]
    [InlineData("Мария", null)]
    [InlineData("Мария", "")]
    [InlineData("Мария", "   ")]
    public void Samo_sobstveno(string ime, string? familiya) =>
        Assert.Equal("Мария", CommentAuthor.Ime(ime, familiya));

    [Theory]
    [InlineData(null, "Петрова")]
    [InlineData("", "Петрова")]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void Bez_sobstveno_nyama_ime(string? ime, string? familiya) =>
        Assert.Null(CommentAuthor.Ime(ime, familiya));

    [Fact]
    public void Dalgoto_ime_se_reze_do_tavana()
    {
        var ime = CommentAuthor.Ime(new string('а', 100), "Петрова");

        Assert.NotNull(ime);
        Assert.True(ime.Length <= BlogLimits.CommentNameMax);
    }
}
