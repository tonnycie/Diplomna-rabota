using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class AttributeRulesTests
{
    [Theory]
    [InlineData(AttributeInputKind.Select, true)]
    [InlineData(AttributeInputKind.Swatch, true)]
    [InlineData(AttributeInputKind.MultiSelect, false)]
    [InlineData(AttributeInputKind.Text, false)]
    [InlineData(AttributeInputKind.Number, false)]
    [InlineData(AttributeInputKind.Boolean, false)]
    public void Os_moze_da_e_samo_spisak_ili_mostra(AttributeInputKind vid, bool ochakvano)
    {
        Assert.Equal(ochakvano, AttributeRules.CanBeVariantAxis(vid));
    }

    [Theory]
    [InlineData(AttributeInputKind.Select, true)]
    [InlineData(AttributeInputKind.MultiSelect, true)]
    [InlineData(AttributeInputKind.Swatch, true)]
    [InlineData(AttributeInputKind.Text, false)]
    [InlineData(AttributeInputKind.Number, false)]
    [InlineData(AttributeInputKind.Boolean, false)]
    public void Rechnik_nosyat_samo_trite_vida(AttributeInputKind vid, bool ochakvano)
    {
        Assert.Equal(ochakvano, AttributeRules.AllowsValues(vid));
    }

    [Theory]
    [InlineData(AttributeInputKind.Number, true)]
    [InlineData(AttributeInputKind.Select, false)]
    [InlineData(AttributeInputKind.Text, false)]
    [InlineData(AttributeInputKind.Swatch, false)]
    public void Edinica_ima_samo_chisloto(AttributeInputKind vid, bool ochakvano)
    {
        Assert.Equal(ochakvano, AttributeRules.AllowsUnit(vid));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public void Pomoshtniyat_tekst_e_zadalzhitelen_za_os_i_za_filtar(
        bool os,
        bool filtar,
        bool ochakvano)
    {
        Assert.Equal(ochakvano, AttributeRules.RequiresHelpText(os, filtar));
    }

    /// <summary>
    /// Нов вид в enum-а трябва да мине през решение, не да наследи
    /// подразбиране. Този тест пада при добавяне на стойност — нарочно: това
    /// е твърдение за класификацията, а не за данни, значи пада точно когато
    /// е нужно решение.
    /// </summary>
    [Fact]
    public void Vsyaka_stoynost_na_vida_e_klasificirana()
    {
        var vsichki = Enum.GetValues<AttributeInputKind>();

        Assert.Equal(6, vsichki.Length);

        Assert.Equal(
            [AttributeInputKind.Select, AttributeInputKind.Swatch],
            AttributeRules.AxisKinds);

        Assert.Equal(
            [AttributeInputKind.Select, AttributeInputKind.MultiSelect, AttributeInputKind.Swatch],
            AttributeRules.ValueKinds);

        // Всяка ос носи речник: бутон без списък от стойности не съществува.
        Assert.All(AttributeRules.AxisKinds, vid => Assert.True(AttributeRules.AllowsValues(vid)));
    }
}
