using Pero.Application.Catalog;

namespace Pero.UnitTests.Catalog;

/// <summary>Списъците на „Свързани продукти“ (Р212), преди базата.</summary>
public class ProductLinksValidatorTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();

    private readonly ProductLinksRequestValidator _validator = new();

    /// <summary>Двата списъка са две места: едно ид може да е и в двата.</summary>
    [Fact]
    public void Prazni_razlichni_i_obshti_idta_minavat()
    {
        Assert.Empty(Greshki([], []));
        Assert.Empty(Greshki([A], [B]));
        Assert.Empty(Greshki([A, B], [B, A]));
    }

    [Fact]
    public void Edno_id_dva_pati_v_edin_spisak_ne_minava()
    {
        const string tekst = "Един и същ продукт е посочен два пъти.";

        Assert.Equal([("Upsells", tekst)], Greshki([A, B, A], [B]));
        Assert.Equal([("Complements", tekst)], Greshki([A], [B, B]));
    }

    [Fact]
    public void Prazno_id_ne_minava()
    {
        const string tekst = "Празно ид в списъка.";

        Assert.Equal([("Upsells", tekst)], Greshki([Guid.Empty], []));

        // Две празни са една грешка, не две: под полето има място за една.
        Assert.Equal([("Complements", tekst)], Greshki([], [Guid.Empty, Guid.Empty]));
    }

    /// <summary>Липсващ списък не е празен: празният трие, а липсващият е грешка.</summary>
    [Fact]
    public void Lipsvasht_spisak_ne_minava()
    {
        Assert.Equal("Upsells", Assert.Single(Greshki(null!, [A])).Pole);
        Assert.Equal("Complements", Assert.Single(Greshki([A], null!)).Pole);
    }

    private (string Pole, string Tekst)[] Greshki(Guid[] upsells, Guid[] complements) =>
        [.. _validator.Validate(new ProductLinksRequest(upsells, complements)).Errors
            .Select(greshka => (greshka.PropertyName, greshka.ErrorMessage))];
}
