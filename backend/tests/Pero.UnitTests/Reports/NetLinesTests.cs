using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Разпределянето на отстъпката и чистата стойност на реда (задача „Анализи“, 1.4).
/// </summary>
public class NetLinesTests
{
    private static Guid G(int n) => new($"00000000-0000-0000-0000-{n:D12}");

    private static NetLineInput Red(int id, decimal stoynost, decimal stavka = 0.20m) =>
        new(G(id), stoynost, stavka);

    [Fact]
    public void Primerat_ot_zadanieto_s_tri_reda()
    {
        var chasti = NetLines.Razpredeli(20.00m, [Red(1, 100.00m), Red(2, 30.00m), Red(3, 49.99m)]);

        Assert.Equal([11.11m, 3.33m, 5.56m], chasti);
        Assert.Equal(20.00m, chasti.Sum());
    }

    /// <summary>Равен остатък: печели по-малкото ид, сравнено в паметта.</summary>
    [Fact]
    public void Ravniyat_ostatak_otiva_na_po_malkoto_id()
    {
        var chasti = NetLines.Razpredeli(0.02m, [Red(1, 0.01m), Red(2, 0.01m), Red(3, 0.01m)]);

        Assert.Equal([0.01m, 0.01m, 0.00m], chasti);
    }

    [Fact]
    public void Redat_na_vhoda_ne_promenya_koy_pecheli()
    {
        var chasti = NetLines.Razpredeli(0.02m, [Red(3, 0.01m), Red(1, 0.01m), Red(2, 0.01m)]);

        Assert.Equal([0.00m, 0.01m, 0.01m], chasti);
    }

    /// <summary>
    /// `Guid.CompareTo` гледа байтовете по реда на полетата, а SQL Server —
    /// последните шест първо. Тези две ид-та се подреждат различно в двата
    /// свята; тук важи паметта.
    /// </summary>
    [Fact]
    public void Sravnenieto_na_id_e_v_pametta_ne_kato_v_sql()
    {
        var malko = Guid.Parse("00000001-0000-0000-0000-ffffffffffff");
        var golyamo = Guid.Parse("00000002-0000-0000-0000-000000000000");

        var chasti = NetLines.Razpredeli(0.01m,
        [
            new NetLineInput(golyamo, 0.01m, 0.20m),
            new NetLineInput(malko, 0.01m, 0.20m),
        ]);

        Assert.Equal([0.00m, 0.01m], chasti);
    }

    [Fact]
    public void Otstapka_nad_sbora_se_sviva_do_nego()
    {
        var chasti = NetLines.Razpredeli(50m, [Red(1, 10m), Red(2, 20m)]);

        Assert.Equal([10m, 20m], chasti);
    }

    [Fact]
    public void Sbor_nula_dava_nuli()
    {
        Assert.Equal([0m, 0m], NetLines.Razpredeli(5m, [Red(1, 0m), Red(2, 0m)]));
    }

    [Fact]
    public void Bez_otstapka_chastite_sa_nuli()
    {
        Assert.Equal([0m, 0m], NetLines.Razpredeli(0m, [Red(1, 10m), Red(2, 20m)]));
    }

    [Fact]
    public void Bez_redove_nyama_chasti()
    {
        Assert.Empty(NetLines.Razpredeli(5m, []));
    }

    [Theory]
    [InlineData(17.37)]
    [InlineData(0.01)]
    [InlineData(99.99)]
    [InlineData(123.45)]
    public void Sborat_na_chastite_e_tochno_otstapkata(decimal otstapka)
    {
        var redove = new[] { Red(1, 12.34m), Red(2, 56.78m), Red(3, 9.10m), Red(4, 45.67m) };

        Assert.Equal(otstapka, NetLines.Razpredeli(otstapka, redove).Sum());
    }

    /// <summary>Писалка за 100,00 € излиза като 83,33 € (решение 1).</summary>
    [Fact]
    public void Chistoto_e_bez_dds_sled_otstapkata()
    {
        Assert.Equal(83.33m, NetLines.Smetni(0m, [Red(1, 100m)])[0].Chisto);

        var redove = NetLines.Smetni(20.00m, [Red(1, 100.00m), Red(2, 30.00m), Red(3, 49.99m)]);

        Assert.Equal([74.08m, 22.23m, 37.03m], redove.Select(red => red.Chisto));
        Assert.Equal([11.11m, 3.33m, 5.56m], redove.Select(red => red.Otstapka));
        Assert.Equal(133.34m, redove.Sum(red => red.Chisto));
    }

    [Fact]
    public void Vsyaka_stavka_e_ot_negoviya_red()
    {
        var redove = NetLines.Smetni(0m, [Red(1, 99.98m, 0.09m), Red(2, 10m, 0m)]);

        Assert.Equal(91.72m, redove[0].Chisto);
        Assert.Equal(10m, redove[1].Chisto);
    }
}
