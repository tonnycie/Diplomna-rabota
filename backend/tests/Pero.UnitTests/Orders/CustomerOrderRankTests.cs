using Pero.Domain.Orders;

namespace Pero.UnitTests.Orders;

/// <summary>
/// Коя поред е поръчката за имейла си (задача „Анализи → четири справки“,
/// 2.1, решение 1): „Тип на клиента“ е към деня на поръчката, не към днес.
/// </summary>
public class CustomerOrderRankTests
{
    private static readonly DateTimeOffset Nachalo = new(2024, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static CustomerOrder Porachka(int nomer, string imeyl, int chasa) =>
        new(Id(nomer), imeyl, Nachalo.AddHours(chasa));

    private static Guid Id(int nomer) => new($"00000000-0000-0000-0000-{nomer:D12}");

    [Theory]
    [InlineData(1, CustomerCategory.New)]
    [InlineData(2, CustomerCategory.Returning)]
    [InlineData(4, CustomerCategory.Returning)]
    [InlineData(5, CustomerCategory.Regular)]
    public void Granicite_po_nomera(int koya, string ochakvan)
    {
        var porachki = Enumerable.Range(1, 6).Select(nomer => Porachka(nomer, "ivan@spravki.test", nomer)).ToList();

        var nomera = CustomerOrderRank.Poredni(porachki);

        Assert.Equal(koya, nomera[Id(koya)]);
        Assert.Equal(ochakvan, CustomerOrderRank.Vid(nomera[Id(koya)]));
    }

    [Fact]
    public void Glavnite_i_malkite_bukvi_sa_edin_klient()
    {
        var nomera = CustomerOrderRank.Poredni(
        [
            Porachka(1, "maria@spravki.test", 0),
            Porachka(2, "Maria@spravki.test", 1),
            Porachka(3, "MARIA@SPRAVKI.TEST", 2),
        ]);

        Assert.Equal([1, 2, 3], new[] { nomera[Id(1)], nomera[Id(2)], nomera[Id(3)] });
    }

    [Fact]
    public void Razlichnite_imeyli_se_broyat_otdelno()
    {
        var nomera = CustomerOrderRank.Poredni(
        [
            Porachka(1, "ivan@spravki.test", 0),
            Porachka(2, "petar@spravki.test", 1),
            Porachka(3, "ivan@spravki.test", 2),
        ]);

        Assert.Equal(1, nomera[Id(1)]);
        Assert.Equal(1, nomera[Id(2)]);
        Assert.Equal(2, nomera[Id(3)]);
    }

    /// <summary>При еднакъв момент решава ид-то, сравнено в паметта — не редът от базата.</summary>
    [Fact]
    public void Ednakav_moment_se_podrezhda_po_id()
    {
        var nomera = CustomerOrderRank.Poredni(
        [
            Porachka(7, "ana@spravki.test", 0),
            Porachka(3, "ana@spravki.test", 0),
        ]);

        Assert.Equal(1, nomera[Id(3)]);
        Assert.Equal(2, nomera[Id(7)]);
    }

    [Fact]
    public void Po_kasna_porachka_ne_mesti_po_rannite()
    {
        var predi = CustomerOrderRank.Poredni([Porachka(1, "ivan@spravki.test", 0)]);
        var sled = CustomerOrderRank.Poredni([Porachka(1, "ivan@spravki.test", 0), Porachka(2, "ivan@spravki.test", 5)]);

        Assert.Equal(1, predi[Id(1)]);
        Assert.Equal(1, sled[Id(1)]);
        Assert.Equal(CustomerCategory.New, CustomerOrderRank.Vid(sled[Id(1)]));
        Assert.Equal(2, sled[Id(2)]);
    }

    [Fact]
    public void Razbarkaniyat_vhod_dava_sashtoto()
    {
        var porachki = Enumerable.Range(1, 40)
            .Select(nomer => Porachka(nomer, $"klient{nomer % 4}@spravki.test", nomer % 7))
            .ToList();
        var razbarkani = porachki.OrderBy(porachka => (porachka.Id.GetHashCode() * 31) ^ 17).Reverse().ToList();

        Assert.Equal(
            CustomerOrderRank.Poredni(porachki).OrderBy(par => par.Key),
            CustomerOrderRank.Poredni(razbarkani).OrderBy(par => par.Key));
    }
}
