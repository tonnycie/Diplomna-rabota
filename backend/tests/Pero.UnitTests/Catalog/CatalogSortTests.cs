using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class CatalogSortTests
{
    private static RecommendedFact Fakt(
        int nomer,
        bool nalichen,
        ProductKind tip,
        int denOtNachaloto) =>
        new(
            new Guid($"00000000-0000-0000-0000-{nomer:D12}"),
            nalichen,
            tip,
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddDays(denOtNachaloto));

    [Fact]
    public void Chetiri_podredbi_ni_poveche_ni_po_malko()
    {
        Assert.Equal(4, CatalogSort.Vsichki.Length);
        Assert.Equal(CatalogSort.Recommended, CatalogSort.Vsichki[0]);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("preporachani", true)]
    [InlineData("cena-nagore", true)]
    [InlineData("cena-nadolu", true)]
    [InlineData("nay-novi", true)]
    [InlineData("populyarnost", false)]
    [InlineData("nay-prodavani", false)]
    [InlineData("price", false)]
    public void Nepoznat_klyuch_ne_minava(string? klyuch, bool ochakvano)
    {
        Assert.Equal(ochakvano, CatalogSort.Poznato(klyuch));
    }

    [Fact]
    public void Prazno_znachi_podrazbiraneto()
    {
        Assert.Equal(CatalogSort.ByPodrazbirane, CatalogSort.Normalizirai(null));
        Assert.Equal(CatalogSort.ByPodrazbirane, CatalogSort.Normalizirai("  "));
        Assert.Equal(CatalogSort.PriceAsc, CatalogSort.Normalizirai(" Cena-Nagore "));
    }

    /// <summary>
    /// Критерий 6, втората половина: „Препоръчани“ показва наличните първи.
    /// </summary>
    [Fact]
    public void Nalichnite_sa_predi_izcherpanite()
    {
        var red = CatalogSort.Preporachani(
        [
            Fakt(1, false, ProductKind.Instrument, 100),
            Fakt(2, true, ProductKind.Instrument, 1),
        ]);

        Assert.Equal(Fakt(2, true, ProductKind.Instrument, 1).Id, red[0]);
    }

    /// <summary>
    /// О24: редкият тип стига горе. Двайсет писалки и три патрончета —
    /// чистата подредба по дата би дала двайсет писалки, а разреждането
    /// слага патронче на второ място.
    /// </summary>
    [Fact]
    public void Redkiyat_tip_stiga_do_parvite_pozicii()
    {
        var fakti = new List<RecommendedFact>();

        for (var i = 1; i <= 20; i++)
        {
            fakti.Add(Fakt(i, true, ProductKind.Instrument, 100 + i));
        }

        fakti.Add(Fakt(90, true, ProductKind.Consumable, 1));
        fakti.Add(Fakt(91, true, ProductKind.Consumable, 2));

        var red = CatalogSort.Preporachani(fakti);
        var parvite = red.Take(4).ToList();

        var konsumativi = parvite.Count(id =>
            fakti.Single(fakt => fakt.Id == id).Kind == ProductKind.Consumable);

        Assert.Equal(2, konsumativi);
    }

    /// <summary>
    /// В рамките на тип редът е по дата надолу — разреждането не разбърква
    /// собствения ред на типа.
    /// </summary>
    [Fact]
    public void V_ramkite_na_tip_po_novoto_e_predi()
    {
        var staro = Fakt(1, true, ProductKind.Instrument, 1);
        var novo = Fakt(2, true, ProductKind.Instrument, 50);

        var red = CatalogSort.Preporachani([staro, novo]);

        Assert.Equal([novo.Id, staro.Id], red);
    }

    [Fact]
    public void Podredbata_e_ustoychiva_pri_edna_i_sashta_data()
    {
        var a = Fakt(1, true, ProductKind.Instrument, 10);
        var b = Fakt(2, true, ProductKind.Instrument, 10);

        Assert.Equal(CatalogSort.Preporachani([a, b]), CatalogSort.Preporachani([b, a]));
    }

    [Fact]
    public void Produkt_bez_data_na_publikuvane_ne_gramva_i_e_posleden_v_tipa()
    {
        var bezData = new RecommendedFact(
            new Guid("00000000-0000-0000-0000-000000000009"),
            true,
            ProductKind.Instrument,
            null);

        var sData = Fakt(1, true, ProductKind.Instrument, 5);

        Assert.Equal([sData.Id, bezData.Id], CatalogSort.Preporachani([bezData, sData]));
    }

    [Fact]
    public void Prazen_spisak_dava_prazen_red()
    {
        Assert.Empty(CatalogSort.Preporachani([]));
    }

    [Fact]
    public void Vsichki_produkti_ostavat_v_reda()
    {
        var fakti = Enumerable.Range(1, 12)
            .Select(nomer => Fakt(nomer, nomer % 2 == 0, (ProductKind)(nomer % 5), nomer))
            .ToList();

        var red = CatalogSort.Preporachani(fakti);

        Assert.Equal(12, red.Count);
        Assert.Equal(12, red.Distinct().Count());
    }
}
