using Pero.Application.Catalog;

namespace Pero.UnitTests.Catalog;

/// <summary>
/// Наборите категории и марки (Р229): `null` значи „само основната“ и минава;
/// подаденият списък е пълният набор — празен е отказ, а основната трябва да е
/// вътре. Дубликатите не са грешка: услугата ги дедупликира като при таговете.
/// </summary>
public class ProductNaboriValidatorTests
{
    private const string PrazniKategorii = "Избери поне една категория.";
    private const string PrazniMarki = "Избери поне една марка.";
    private const string OsnovnataKategoriya = "Основната категория трябва да е сред избраните.";
    private const string OsnovnataMarka = "Основната марка трябва да е сред избраните.";

    private static readonly Guid Kategoriya = Guid.NewGuid();
    private static readonly Guid Marka = Guid.NewGuid();

    private readonly ProductUpdateRequestValidator _update = new();
    private readonly ProductCreateRequestValidator _create = new();

    [Fact]
    public void Bez_spisaci_minava() => Assert.Empty(Greshki(null, null));

    [Fact]
    public void Spisak_s_osnovnata_minava() =>
        Assert.Empty(Greshki([Guid.NewGuid(), Kategoriya], [Marka, Guid.NewGuid()]));

    [Fact]
    public void Prazen_spisak_kategorii_e_otkaz() =>
        Assert.Equal([("CategoryIds", PrazniKategorii)], Greshki([], [Marka]));

    [Fact]
    public void Prazen_spisak_marki_e_otkaz() =>
        Assert.Equal([("BrandIds", PrazniMarki)], Greshki([Kategoriya], []));

    [Fact]
    public void Osnovna_kategoriya_izvan_spisaka_e_otkaz() =>
        Assert.Equal(
            [("CategoryIds", OsnovnataKategoriya)],
            Greshki([Guid.NewGuid()], [Marka]));

    [Fact]
    public void Osnovna_marka_izvan_spisaka_e_otkaz() =>
        Assert.Equal(
            [("BrandIds", OsnovnataMarka)],
            Greshki([Kategoriya], [Guid.NewGuid()]));

    [Fact]
    public void Dublikatite_ne_sa_greshka() =>
        Assert.Empty(Greshki([Kategoriya, Kategoriya], [Marka, Marka]));

    /// <summary>
    /// Празна основна категория се казва от своето правило; наборът мълчи, за
    /// да не излязат две грешки за едно и също.
    /// </summary>
    [Fact]
    public void Prazna_osnovna_ne_dubla_greshkata_na_nabora()
    {
        var zayavka = Zayavka([Guid.NewGuid()], [Marka]) with { CategoryId = Guid.Empty };

        Assert.Equal(
            [("CategoryId", "Основната категория е задължителна.")],
            [.. _update.Validate(zayavka).Errors
                .Select(greshka => (greshka.PropertyName, greshka.ErrorMessage))]);
    }

    /// <summary>Същите правила важат и при създаване.</summary>
    [Fact]
    public void Sazdavaneto_minava_prez_sashtite_pravila()
    {
        var zayavka = new ProductCreateRequest(
            "Писалка", null, "Instrument", Kategoriya, Marka, null, null, null, null,
            null, null, null, null, null, null, false, null, null, null, null,
            null, null, null,
            CategoryIds: [],
            BrandIds: [Guid.NewGuid()]);

        Assert.Equal(
            [("CategoryIds", PrazniKategorii), ("BrandIds", OsnovnataMarka)],
            [.. _create.Validate(zayavka).Errors
                .Select(greshka => (greshka.PropertyName, greshka.ErrorMessage))]);
    }

    private static ProductUpdateRequest Zayavka(
        IReadOnlyList<Guid>? kategorii,
        IReadOnlyList<Guid>? marki) =>
        new(
            "Писалка", null, "Instrument", Kategoriya, Marka, null, null, null, null,
            null, null, null, null, null, null, false, null, null, null, null, null,
            CategoryIds: kategorii,
            BrandIds: marki);

    private (string, string)[] Greshki(
        IReadOnlyList<Guid>? kategorii,
        IReadOnlyList<Guid>? marki) =>
        [.. _update.Validate(Zayavka(kategorii, marki)).Errors
            .Select(greshka => (greshka.PropertyName, greshka.ErrorMessage))];
}
