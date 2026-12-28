using Pero.Application.Catalog;
using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class ProductShortDescriptionTests
{
    [Fact]
    public void Dvete_se_smenyat_zaedno()
    {
        var produkt = new Product();

        produkt.SetShortDescription("<p onclick=\"x()\">Перо <strong>18K</strong></p><p>и лак</p>");

        Assert.Equal("<p>Перо <strong>18K</strong></p><p>и лак</p>", produkt.ShortDescription);
        Assert.Equal("Перо 18K и лак", produkt.ShortDescriptionText);

        produkt.SetShortDescription(null);

        Assert.Equal(string.Empty, produkt.ShortDescription);
        Assert.Equal(string.Empty, produkt.ShortDescriptionText);
    }

    /// <summary>Скриптът не е видим текст и не бива да изяжда от тавана.</summary>
    [Theory]
    [InlineData(2000, true)]
    [InlineData(2001, false)]
    public void Tavanat_e_varhu_vidimiya_tekst(int znatsi, bool minava)
    {
        var html = $"<script>{new string('x', 500)}</script><h2><em>{new string('а', znatsi)}</em></h2>";

        var zayavka = new ProductUpdateRequest(
            "Име", null, "Instrument", Guid.NewGuid(), Guid.NewGuid(), null, html, null,
            null, null, null, null, null, null, null, false, null, null, null, null, null);

        var rezultat = new ProductUpdateRequestValidator().Validate(zayavka);

        Assert.Equal(minava, rezultat.IsValid);
    }
}
