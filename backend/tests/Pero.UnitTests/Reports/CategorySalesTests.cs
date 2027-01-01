using Pero.Domain.Catalog;
using Pero.Domain.Reports;

namespace Pero.UnitTests.Reports;

/// <summary>
/// Продажбите по категории (задача „Анализи → четири справки“, 2.3, решения 5
/// и 6): всяка продажба — във всяка категория на продукта и във всичките им
/// родители, във всяка по веднъж; продукт без категория — в „Без категория“.
/// </summary>
public class CategorySalesTests
{
    private static readonly Guid Pisane = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid Pisalki = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid Roleri = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly Guid Podaratsi = Guid.Parse("10000000-0000-0000-0000-000000000004");

    private static readonly Dictionary<Guid, string> Patishta = new()
    {
        [Pisane] = CategoryTree.BuildPath(null, Pisane),
        [Pisalki] = CategoryTree.BuildPath(CategoryTree.BuildPath(null, Pisane), Pisalki),
        [Roleri] = CategoryTree.BuildPath(CategoryTree.BuildPath(null, Pisane), Roleri),
        [Podaratsi] = CategoryTree.BuildPath(null, Podaratsi),
    };

    private static Guid Porachka(int nomer) => new($"20000000-0000-0000-0000-{nomer:D12}");

    [Fact]
    public void Roditelite_vlizat_vednazh()
    {
        // Продукт и в „Писалки“, и в родителя ѝ „Писане“: в „Писане“ е веднъж.
        var kategorii = CategorySales.SRoditelite([Pisalki, Pisane], Patishta);

        Assert.Equal(new HashSet<Guid> { Pisane, Pisalki }, kategorii.ToHashSet());
    }

    [Fact]
    public void Neizvestna_kategoriya_se_propuska()
    {
        var kategorii = CategorySales.SRoditelite([Guid.Parse("99999999-0000-0000-0000-000000000000"), Roleri], Patishta);

        Assert.Equal(new HashSet<Guid> { Pisane, Roleri }, kategorii.ToHashSet());
    }

    /// <summary>Сцената от 3.1 в малко: числата на 4.2.</summary>
    [Fact]
    public void Scenata_v_malko()
    {
        var kategoriiNaProdukta = new Dictionary<string, IReadOnlyCollection<Guid>>
        {
            ["A"] = [Pisalki, Podaratsi],
            ["B"] = [Pisalki, Pisane],
            ["V"] = [Roleri],
        };

        var redove = new List<CategorySaleLine>
        {
            new("A", Porachka(1), 1, 83.33m),
            new("A", Porachka(2), 1, 75.00m),
            new("B", Porachka(2), 3, 22.50m),
            new("V", Porachka(3), 2, 83.32m),
            new("B", Porachka(4), 1, 7.50m),
            new("V", Porachka(4), 1, 37.49m),
            new("A", Porachka(6), 1, 91.74m),
            new("V", Porachka(8), 1, 38.30m),
            new("I", Porachka(8), 1, 9.19m),
            new("B", Porachka(10), 3, 25.00m),
        };

        var rezultat = CategorySales.Smetni(redove, kategoriiNaProdukta, Patishta);

        Assert.Equal(new CategorySums(14, 464.18m, 3, 7), rezultat.PoKategoriya[Pisane]);
        Assert.Equal(new CategorySums(10, 305.07m, 2, 5), rezultat.PoKategoriya[Pisalki]);
        Assert.Equal(new CategorySums(4, 159.11m, 1, 3), rezultat.PoKategoriya[Roleri]);
        Assert.Equal(new CategorySums(3, 250.07m, 1, 3), rezultat.PoKategoriya[Podaratsi]);
        Assert.Equal(new CategorySums(1, 9.19m, 1, 1), rezultat.BezKategoriya);

        // „Общо“ брои всяка продажба веднъж.
        Assert.Equal(new CategorySums(15, 473.37m, 4, 7), CategorySales.Sbor(redove));
    }

    [Fact]
    public void Bez_prodazhbi_kategoriyata_ya_nyama()
    {
        var rezultat = CategorySales.Smetni(
            [new CategorySaleLine("V", Porachka(1), 1, 10m)],
            new Dictionary<string, IReadOnlyCollection<Guid>> { ["V"] = [Roleri] },
            Patishta);

        Assert.False(rezultat.PoKategoriya.ContainsKey(Podaratsi));
        Assert.False(rezultat.PoKategoriya.ContainsKey(Pisalki));
        Assert.Equal(default, rezultat.BezKategoriya);
    }

    /// <summary>Ид от семето, а не `Guid.NewGuid()`: при всяко пускане излизат същите дървета.</summary>
    private static Guid SluchaenId(Random sluchay)
    {
        var baytove = new byte[16];
        sluchay.NextBytes(baytove);

        return new Guid(baytove);
    }

    /// <summary>
    /// Критерий 6 върху 2000 случайни дървета и поръчки (фиксирано семе):
    /// родителят никога не е по-малък от детето си, а числото на категория е
    /// сборът на редовете, чиите продукти имат категория в поддървото ѝ.
    /// </summary>
    [Fact]
    public void Dve_hilyadi_sluchayni_darveta()
    {
        var sluchay = new Random(20270101);

        for (var opit = 0; opit < 2000; opit++)
        {
            var patishta = new Dictionary<Guid, string>();
            var spisak = new List<Guid>();

            var broyKategorii = sluchay.Next(1, 12);

            for (var i = 0; i < broyKategorii; i++)
            {
                var id = SluchaenId(sluchay);
                var roditel = spisak.Count > 0 && sluchay.Next(3) > 0 ? spisak[sluchay.Next(spisak.Count)] : (Guid?)null;
                var patNaRoditelya = roditel is { } r ? patishta[r] : null;

                if (patNaRoditelya is not null && CategoryTree.DepthOf(patNaRoditelya) >= CategoryTree.MaxDepth - 1)
                {
                    patNaRoditelya = null;
                }

                patishta[id] = CategoryTree.BuildPath(patNaRoditelya, id);
                spisak.Add(id);
            }

            var kategoriiNaProdukta = new Dictionary<string, IReadOnlyCollection<Guid>>();

            for (var p = 0; p < 6; p++)
            {
                // Продукт с 0–3 категории; с нула е „Без категория“.
                kategoriiNaProdukta[$"p{p}"] = Enumerable.Range(0, sluchay.Next(0, 4))
                    .Select(_ => spisak[sluchay.Next(spisak.Count)])
                    .ToList();
            }

            var redove = Enumerable.Range(0, sluchay.Next(0, 20))
                .Select(_ => new CategorySaleLine(
                    $"p{sluchay.Next(7)}",
                    Porachka(sluchay.Next(8)),
                    sluchay.Next(1, 5),
                    sluchay.Next(0, 20000) / 100m))
                .ToList();

            var rezultat = CategorySales.Smetni(redove, kategoriiNaProdukta, patishta);

            foreach (var (kategoriya, sumi) in rezultat.PoKategoriya)
            {
                var vPoddarvoto = redove
                    .Where(red => kategoriiNaProdukta.GetValueOrDefault(red.ProductKey) is { } negovi
                        && negovi.Any(drug => CategoryTree.IsInSubtree(patishta[drug], patishta[kategoriya])))
                    .ToList();

                Assert.Equal(CategorySales.Sbor(vPoddarvoto), sumi);

                var veriga = CategoryTree.IdsInPath(patishta[kategoriya]);

                if (veriga.Count >= 2)
                {
                    var roditel = rezultat.PoKategoriya[veriga[^2]];

                    Assert.True(roditel.Broyki >= sumi.Broyki);
                    Assert.True(roditel.Chisto >= sumi.Chisto);
                    Assert.True(roditel.Produkti >= sumi.Produkti);
                    Assert.True(roditel.Porachki >= sumi.Porachki);
                }
            }

            // Всеки ред е или в поне една категория, или в „Без категория“.
            var bez = redove.Where(red => kategoriiNaProdukta.GetValueOrDefault(red.ProductKey) is not { Count: > 0 }).ToList();

            Assert.Equal(CategorySales.Sbor(bez), rezultat.BezKategoriya);
        }
    }
}
