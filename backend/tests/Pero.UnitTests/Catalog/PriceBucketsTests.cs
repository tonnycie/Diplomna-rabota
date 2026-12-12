using Pero.Domain.Catalog;

namespace Pero.UnitTests.Catalog;

public class PriceBucketsTests
{
    [Fact]
    public void Intervalite_vliazat_v_tavana()
    {
        var intervali = PriceBuckets.Buckets(5m, 2500m);

        Assert.True(intervali.Count <= PriceBuckets.MaksimumIntervali);
        Assert.True(intervali.Count >= 2);
    }

    /// <summary>
    /// Първият започва от нула, последният е отворен: инак най-скъпият
    /// продукт пада от филтъра, щом влезе по-скъп.
    /// </summary>
    [Fact]
    public void Parviyat_trugva_ot_nula_posledniyat_e_otvoren()
    {
        var intervali = PriceBuckets.Buckets(12m, 420m);

        Assert.Equal(0m, intervali[0].From);
        Assert.Null(intervali[^1].To);
    }

    [Fact]
    public void Intervalite_se_dokosvat_bez_dupka_i_bez_prepokrivane()
    {
        var intervali = PriceBuckets.Buckets(3m, 900m);

        for (var i = 1; i < intervali.Count; i++)
        {
            Assert.Equal(intervali[i - 1].To, intervali[i].From);
        }
    }

    /// <summary>
    /// Долната граница включва, горната не. Проверява се върху самата
    /// граница, защото точно там двата интервала биха броили един продукт
    /// два пъти.
    /// </summary>
    [Fact]
    public void Granicata_prinadlezhi_na_gorniya_interval()
    {
        var dolen = new PriceBucket(50m, 100m);
        var goren = new PriceBucket(100m, 200m);

        Assert.False(dolen.Contains(100m));
        Assert.True(goren.Contains(100m));
        Assert.True(dolen.Contains(50m));
    }

    [Fact]
    public void Edna_cena_ne_dava_filtar()
    {
        Assert.Empty(PriceBuckets.Buckets(49m, 49m));
    }

    /// <summary>
    /// Между 12 и 20 € няма праг от стълбата. Филтър с една опция не
    /// филтрира — мястото остава на филтър, който върши работа.
    /// </summary>
    [Fact]
    public void Diapazon_bez_prag_ot_stalbata_ne_dava_filtar()
    {
        Assert.Empty(PriceBuckets.Buckets(12m, 20m));
    }

    [Fact]
    public void Obarnat_diapazon_ne_dava_filtar()
    {
        Assert.Empty(PriceBuckets.Buckets(500m, 10m));
    }

    [Fact]
    public void Klyuchat_v_adresa_e_ot_do_ili_otvoren()
    {
        Assert.Equal("50-100", new PriceBucket(50m, 100m).Key);
        Assert.Equal("1000-", new PriceBucket(1000m, null).Key);
    }

    [Theory]
    [InlineData("50-100", 50, 100)]
    [InlineData("1000-", 1000, null)]
    [InlineData("-50", 0, 50)]
    [InlineData(" 50 - 100 ", 50, 100)]
    public void Chete_se_i_otvoreniyat_i_zatvoreniyat_zapis(
        string vhod,
        int ot,
        int? do_)
    {
        var interval = PriceBuckets.Parse(vhod);

        Assert.NotNull(interval);
        Assert.Equal(ot, interval!.Value.From);
        Assert.Equal(do_, interval.Value.To);
    }

    /// <summary>
    /// `50-abc` НЕ значи „от 50 нагоре“. Тих отказ би показал резултат, който
    /// не отговаря на лентата с приложени филтри — тоест адресът лъже.
    /// </summary>
    [Theory]
    [InlineData("50-abc")]
    [InlineData("abc-50")]
    [InlineData("abc")]
    [InlineData("50")]
    [InlineData("10-20-30")]
    [InlineData("100-50")]
    [InlineData("100-100")]
    [InlineData("-10--5")]
    [InlineData("")]
    [InlineData(null)]
    public void Nerazbiraema_stoynost_dava_nishto(string? vhod)
    {
        Assert.Null(PriceBuckets.Parse(vhod));
    }
}
