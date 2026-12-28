using Pero.Domain.Carts;
using Pero.Domain.Catalog;
using Pero.Domain.Stock;

namespace Pero.UnitTests.Stock;

/// <summary>Р207: дали нещо може да се купи, казва едно правило.</summary>
public class StockAvailabilityTests
{
    /// <summary>Таблица Б от договора, ред по ред.</summary>
    [Theory]
    [InlineData(true, 12, 5, StockStatus.OutOfStock, true, 12, false)]
    [InlineData(true, 4, 5, StockStatus.OutOfStock, true, 4, true)]
    [InlineData(true, 250, null, StockStatus.OutOfStock, true, 99, false)]
    [InlineData(true, 0, 5, StockStatus.InStock, false, 0, false)]
    [InlineData(false, 28, 50, StockStatus.InStock, true, 99, false)]
    [InlineData(false, 28, 5, StockStatus.OutOfStock, false, 0, false)]
    public void Tablicata_e_edna(
        bool sledi, int nalichnost, int? prag, StockStatus status,
        bool mozhe, int nayMnogo, bool posledni)
    {
        var fakti = new StockFacts(sledi, nalichnost, prag, status);

        Assert.Equal(mozhe, StockAvailability.MozheDaSeKupi(fakti));
        Assert.Equal(nayMnogo, StockAvailability.NayMnogo(fakti));
        Assert.Equal(posledni, StockAvailability.PosledniBroyki(fakti));
    }

    public static TheoryData<bool, int, int?, StockStatus> VsichkiSachetaniya()
    {
        var redove = new TheoryData<bool, int, int?, StockStatus>();

        foreach (var sledi in new[] { true, false })
        foreach (var nalichnost in new[] { 0, 1, 4, 5, 6, 99, 100, 250 })
        foreach (var prag in new int?[] { null, 0, 1, 5, 300 })
        foreach (var status in Enum.GetValues<StockStatus>())
        {
            redove.Add(sledi, nalichnost, prag, status);
        }

        return redove;
    }

    /// <summary>
    /// Правилото е записано два пъти: като функция и като израз за базата.
    /// Разминат ли се, каталогът показва едно, а количката друго.
    /// </summary>
    [Theory]
    [MemberData(nameof(VsichkiSachetaniya))]
    public void Izrazat_za_bazata_kazva_sashtoto(
        bool sledi, int nalichnost, int? prag, StockStatus status)
    {
        var fakti = new StockFacts(sledi, nalichnost, prag, status);
        var variant = new ProductVariant
        {
            TrackStock = sledi,
            Stock = nalichnost,
            LowStockThreshold = prag,
            StockStatus = status,
        };

        Assert.Equal(StockFacts.Of(variant), fakti);
        Assert.Equal(
            StockAvailability.MozheDaSeKupi(fakti),
            StockAvailability.ZaProdazhba.Compile()(variant));
        Assert.NotEqual(
            StockAvailability.MozheDaSeKupi(fakti),
            StockAvailability.Neprodavaem.Compile()(variant));
        Assert.Equal(
            StockAvailability.PodPraga(fakti),
            StockAvailability.PodPragaSi.Compile()(variant));

        foreach (var kolichestvo in new[] { 1, 5, 99, 100 })
        {
            Assert.Equal(
                StockAvailability.Stiga(fakti, kolichestvo),
                StockAvailability.StigaZa(kolichestvo).Compile()(variant));
        }
    }

    [Theory]
    [InlineData(true, 0, null, StockStatus.InStock, StockState.OutOfStock)]
    [InlineData(true, 3, 5, StockStatus.OutOfStock, StockState.Low)]
    [InlineData(true, 6, 5, StockStatus.OutOfStock, StockState.InStock)]
    [InlineData(false, 0, 5, StockStatus.InStock, StockState.InStock)]
    [InlineData(false, 9, null, StockStatus.OutOfStock, StockState.OutOfStock)]
    public void Sastoyanieto_za_kutiyata(
        bool sledi, int nalichnost, int? prag, StockStatus status, string ochakvano) =>
        Assert.Equal(
            ochakvano,
            StockAvailability.Sastoyanie(new StockFacts(sledi, nalichnost, prag, status)));

    /// <summary>Старото число на вариант без следене не излиза никъде.</summary>
    [Fact]
    public void Bez_sledene_chisloto_e_nula()
    {
        Assert.Equal(0, StockAvailability.Pokazano(
            new StockFacts(false, 28, 5, StockStatus.InStock)));
        Assert.Equal(28, StockAvailability.Pokazano(
            new StockFacts(true, 28, 5, StockStatus.InStock)));
    }

    [Fact]
    public void Tavanat_e_tozi_na_kolichkata() =>
        Assert.Equal(
            CartLimits.MaksimumKolichestvoNaRed,
            StockAvailability.NayMnogo(new StockFacts(true, 100_000, null, StockStatus.OutOfStock)));

    /// <summary>
    /// EF приема първата стойност за „не е зададено“ и при нов ред я заменя с
    /// подразбирането на базата, което е `OutOfStock`.
    /// </summary>
    [Fact]
    public void Parvata_stoynost_e_izcherpan() =>
        Assert.Equal(default, StockStatus.OutOfStock);
}
