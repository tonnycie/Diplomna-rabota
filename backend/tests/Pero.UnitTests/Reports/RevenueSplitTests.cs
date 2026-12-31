using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Разделянето на поръчката на седемте суми на „Приходи“ (задача „Анализи →
/// Приходи“, 2.1 и 2.2).
/// </summary>
public class RevenueSplitTests
{
    private static Guid G(int n) => new($"00000000-0000-0000-0000-{n:D12}");

    private static NetLineInput Red(int id, decimal stoynost, decimal stavka = 0.20m) =>
        new(G(id), stoynost, stavka);

    /// <summary>К3: три реда, отстъпка 20,00 €, доставка 4,90 €.</summary>
    [Fact]
    public void K3_s_kupon_i_dostavka()
    {
        var sumi = RevenueSplit.Smetni(
            20.00m,
            [Red(1, 100.00m), Red(2, 30.00m), Red(3, 49.99m)],
            4.90m,
            0.20m,
            varnata: false);

        Assert.Equal(new RevenueSums(149.99m, 0m, 16.65m, 133.34m, 27.47m, 4.08m, 164.89m, 1), sumi);
    }

    /// <summary>К1: един ред, доставка 4,90 €: основата 4,08, данъкът 0,82 отива в ДДС.</summary>
    [Fact]
    public void K1_dostavkata_se_deli_na_osnova_i_dds()
    {
        var sumi = RevenueSplit.Smetni(0m, [Red(1, 100.00m)], 4.90m, 0.20m, varnata: false);

        Assert.Equal(new RevenueSums(83.33m, 0m, 0m, 83.33m, 17.49m, 4.08m, 104.90m, 1), sumi);
    }

    /// <summary>
    /// К5: върната, с купон 5,00 €. Брутното и отстъпката остават, „Върнати“ е
    /// чистото, а чисти, ДДС, доставка, общо и поръчки са нула.
    /// </summary>
    [Fact]
    public void K5_varnata_s_kupon()
    {
        var sumi = RevenueSplit.Smetni(5.00m, [Red(1, 50.00m)], 4.90m, 0.20m, varnata: true);

        Assert.Equal(new RevenueSums(41.67m, 37.50m, 4.17m, 0m, 0m, 0m, 0m, 0), sumi);
    }

    /// <summary>К7: ставка 0,09 и за реда, и за доставката.</summary>
    [Fact]
    public void K7_s_namalena_stavka()
    {
        var sumi = RevenueSplit.Smetni(0m, [Red(1, 99.98m, 0.09m)], 2.50m, 0.09m, varnata: false);

        Assert.Equal(new RevenueSums(91.72m, 0m, 0m, 91.72m, 8.47m, 2.29m, 102.48m, 1), sumi);
    }

    [Fact]
    public void Nulevata_stavka_e_bez_dds()
    {
        var sumi = RevenueSplit.Smetni(0m, [Red(1, 12.34m, 0m)], 3.00m, 0m, varnata: false);

        Assert.Equal(new RevenueSums(12.34m, 0m, 0m, 12.34m, 0m, 3.00m, 15.34m, 1), sumi);
    }

    [Fact]
    public void Sborat_e_pole_po_pole()
    {
        var a = new RevenueSums(1m, 2m, 3m, 4m, 5m, 6m, 7m, 1);
        var b = new RevenueSums(10m, 20m, 30m, 40m, 50m, 60m, 70m, 2);

        Assert.Equal(new RevenueSums(11m, 22m, 33m, 44m, 55m, 66m, 77m, 3), RevenueSums.Sbor([a, b]));
        Assert.Equal(RevenueSums.Nula, RevenueSums.Sbor([]));
    }

    /// <summary>
    /// 2.2: петте равенства върху 12 000 случайни поръчки с фиксирано семе —
    /// 1–6 реда, ставки 0,20 / 0,09 / 0, отстъпка от нула до цялата сума,
    /// доставка 0 и повече, всяка десета върната.
    /// </summary>
    [Fact]
    public void Petite_ravenstva_za_12000_sluchayni_porachki()
    {
        var sluchaen = new Random(20261231);
        decimal[] stavki = [0.20m, 0.09m, 0m];
        var narusheniya = new List<string>();
        var varnati = 0;

        for (var n = 0; n < 12_000; n++)
        {
            var broyRedove = sluchaen.Next(1, 7);
            var redove = new List<NetLineInput>(broyRedove);

            for (var i = 0; i < broyRedove; i++)
            {
                var cena = sluchaen.Next(1, 50_000) / 100m;
                var broy = sluchaen.Next(1, 6);

                redove.Add(new NetLineInput(Guid.NewGuid(), cena * broy, stavki[sluchaen.Next(stavki.Length)]));
            }

            var sborNaRedovete = redove.Sum(red => red.LineTotal);

            // Отстъпка от нула до цялата сума: всяка трета е нула, иначе случайна.
            var otstapka = sluchaen.Next(3) == 0
                ? 0m
                : Math.Round(sborNaRedovete * (decimal)sluchaen.NextDouble(), 2, MidpointRounding.AwayFromZero);
            var dostavka = sluchaen.Next(4) == 0 ? 0m : sluchaen.Next(1, 3000) / 100m;
            var stavkaNaPorachkata = stavki[sluchaen.Next(stavki.Length)];
            var varnata = sluchaen.Next(10) == 0;

            if (varnata)
            {
                varnati++;
            }

            var s = RevenueSplit.Smetni(otstapka, redove, dostavka, stavkaNaPorachkata, varnata);
            var chistiOtProdukti = NetLines.Smetni(otstapka, redove).Sum(red => red.Chisto);
            var ime = $"№{n} ({otstapka}; {dostavka}; {varnata})";

            if (s.Net != s.Gross - s.Returns - s.Coupons)
            {
                narusheniya.Add($"{ime}: чисти ≠ брутни − върнати − отстъпки");
            }

            if (s.Total != s.Net + s.Vat + s.Shipping)
            {
                narusheniya.Add($"{ime}: общо ≠ чисти + ДДС + доставка");
            }

            if (!varnata && s.Total != sborNaRedovete - otstapka + dostavka)
            {
                narusheniya.Add($"{ime}: общо ≠ платеното");
            }

            if (s.Gross < 0 || s.Returns < 0 || s.Coupons < 0 || s.Net < 0 || s.Vat < 0 || s.Shipping < 0 || s.Total < 0)
            {
                narusheniya.Add($"{ime}: отрицателна сума");
            }

            if ((varnata ? s.Returns : s.Net) != chistiOtProdukti || (varnata && s.Net != 0m))
            {
                narusheniya.Add($"{ime}: чистото ≠ NetLines.Smetni");
            }
        }

        Assert.Empty(narusheniya);
        Assert.InRange(varnati, 1_000, 1_400);
    }
}
