using Pero.Application.Catalog;

namespace Pero.UnitTests.Catalog;

/// <summary>
/// Границите на `pageSize` при списъците, които панелът иска наведнъж (Д14).
/// Валидаторът пускаше до 100, а екранът искаше 200: отговорът беше 400 и
/// падащият списък с марки стоеше празен. Таблицата с продукти ползва същия
/// таван: броят на страница се избира от служителя (Р172).
/// </summary>
public class ListQueryValidatorsTests
{
    private readonly BrandQueryValidator _marki = new();
    private readonly TagQueryValidator _tagove = new();
    private readonly ProductQueryValidator _produkti = new();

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

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public void Produkti_razmer_v_granicite_minava(int razmer)
    {
        var rezultat = _produkti.Validate(new ProductQuery { PageSize = razmer });

        Assert.True(rezultat.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public void Produkti_razmer_izvan_granicite_ne_minava(int razmer)
    {
        var rezultat = _produkti.Validate(new ProductQuery { PageSize = razmer });

        var greshka = Assert.Single(rezultat.Errors);

        Assert.Equal(nameof(ProductQuery.PageSize), greshka.PropertyName);
        Assert.Equal("Големината на страницата е между 1 и 200.", greshka.ErrorMessage);
    }

    [Fact]
    public void Podrazbiraneto_na_servara_ostava_dvadeset_i_pet()
    {
        // Таблицата в панела винаги праща свой брой. Чужда заявка без `pageSize` не
        // бива да стане четири пъти по-тежка заради екрана.
        Assert.Equal(25, new ProductQuery().PageSize);
    }
}
