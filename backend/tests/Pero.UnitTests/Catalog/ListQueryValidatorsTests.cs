using Pero.Application.Catalog;

namespace Pero.UnitTests.Catalog;

/// <summary>
/// Границите на `pageSize` при списъците, които панелът иска наведнъж (Д14).
/// Валидаторът пускаше до 100, а екранът искаше 200: отговорът беше 400 и
/// падащият списък с марки стоеше празен.
/// </summary>
public class ListQueryValidatorsTests
{
    private readonly BrandQueryValidator _marki = new();
    private readonly TagQueryValidator _tagove = new();

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public void Marki_razmer_v_granicite_minava(int razmer)
    {
        var rezultat = _marki.Validate(new BrandQuery { PageSize = razmer });

        Assert.True(rezultat.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public void Marki_razmer_izvan_granicite_ne_minava(int razmer)
    {
        var rezultat = _marki.Validate(new BrandQuery { PageSize = razmer });

        var greshka = Assert.Single(rezultat.Errors);

        Assert.Equal(nameof(BrandQuery.PageSize), greshka.PropertyName);
        Assert.Equal("Размерът на страницата е между 1 и 200.", greshka.ErrorMessage);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public void Tagove_razmer_v_granicite_minava(int razmer)
    {
        var rezultat = _tagove.Validate(new TagQuery { PageSize = razmer });

        Assert.True(rezultat.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public void Tagove_razmer_izvan_granicite_ne_minava(int razmer)
    {
        var rezultat = _tagove.Validate(new TagQuery { PageSize = razmer });

        var greshka = Assert.Single(rezultat.Errors);

        Assert.Equal(nameof(TagQuery.PageSize), greshka.PropertyName);
        Assert.Equal("Размерът на страницата е между 1 и 200.", greshka.ErrorMessage);
    }
}
