using Pero.Domain.Catalog;

namespace Pero.Domain.Reports;

/// <summary>Ред от поръчка за сметката по категории.</summary>
/// <param name="ProductKey">Ключът на продукта в справките (ид или име и код).</param>
/// <param name="Chisto">Чистата стойност на реда (`NetLines`).</param>
public readonly record struct CategorySaleLine(string ProductKey, Guid OrderId, int Broyki, decimal Chisto);

/// <param name="Produkti">РАЗЛИЧНИ продукти.</param>
/// <param name="Porachki">РАЗЛИЧНИ поръчки.</param>
public readonly record struct CategorySums(int Broyki, decimal Chisto, int Produkti, int Porachki);

/// <param name="PoKategoriya">Само категориите с продажби.</param>
/// <param name="BezKategoriya">Редовете на продукти без нито една позната категория — изтритите от каталога.</param>
public sealed record CategorySalesResult(
    IReadOnlyDictionary<Guid, CategorySums> PoKategoriya,
    CategorySums BezKategoriya);

/// <summary>
/// Продажбите по категории (задача „Анализи → четири справки“, 2.3, решения 5
/// и 6).
///
/// **Продажбата се брои във всяка категория на продукта** (основната и
/// връзките, Р229) **и във всичките им родители, във всяка по веднъж.** Така
/// работят и броячът на страницата „Категории“, и категориите в магазина.
/// Писалка и в „Писалки“, и в родителя ѝ „Писане“ влиза в „Писане“ веднъж.
/// Затова родителят никога не е по-малък от детето си, а сборът на редовете е
/// по-голям от „Общо“ — „Общо“ (<see cref="Sbor"/>) брои всяка продажба веднъж.
///
/// Продукт без категория (изтрит от каталога) влиза в „Без категория“, за да
/// излиза „Общо“.
/// </summary>
public static class CategorySales
{
    /// <summary>
    /// Категориите на продукта заедно с родителите им, всяка веднъж. Предците са
    /// от материализирания път (`CategoryTree.IdsInPath`); непознатите се пропускат.
    /// </summary>
    public static IReadOnlySet<Guid> SRoditelite(IEnumerable<Guid> kategorii, IReadOnlyDictionary<Guid, string> patishta)
    {
        var izhod = new HashSet<Guid>();

        foreach (var kategoriya in kategorii)
        {
            if (!patishta.TryGetValue(kategoriya, out var pat))
            {
                continue;
            }

            foreach (var vazel in CategoryTree.IdsInPath(pat))
            {
                if (patishta.ContainsKey(vazel))
                {
                    izhod.Add(vazel);
                }
            }
        }

        return izhod;
    }

    /// <param name="kategoriiNaProdukta">Преките категории на всеки продукт по ключа му; липсващ ключ е „без категория“.</param>
    /// <param name="patishta">Материализираните пътища на категориите (Р19).</param>
    public static CategorySalesResult Smetni(
        IEnumerable<CategorySaleLine> redove,
        IReadOnlyDictionary<string, IReadOnlyCollection<Guid>> kategoriiNaProdukta,
        IReadOnlyDictionary<Guid, string> patishta)
    {
        var poKategoriya = new Dictionary<Guid, List<CategorySaleLine>>();
        var bez = new List<CategorySaleLine>();
        var sRoditelite = new Dictionary<string, IReadOnlySet<Guid>>();

        foreach (var red in redove)
        {
            if (!sRoditelite.TryGetValue(red.ProductKey, out var negovi))
            {
                negovi = kategoriiNaProdukta.TryGetValue(red.ProductKey, out var preki)
                    ? SRoditelite(preki, patishta)
                    : new HashSet<Guid>();
                sRoditelite[red.ProductKey] = negovi;
            }

            if (negovi.Count == 0)
            {
                bez.Add(red);
                continue;
            }

            foreach (var kategoriya in negovi)
            {
                if (!poKategoriya.TryGetValue(kategoriya, out var spisak))
                {
                    spisak = [];
                    poKategoriya[kategoriya] = spisak;
                }

                spisak.Add(red);
            }
        }

        return new CategorySalesResult(
            poKategoriya.ToDictionary(par => par.Key, par => Sbor(par.Value)),
            Sbor(bez));
    }

    /// <summary>Сборът на редовете, всеки веднъж: бройки, чисти, РАЗЛИЧНИ продукти и поръчки.</summary>
    public static CategorySums Sbor(IEnumerable<CategorySaleLine> redove)
    {
        var spisak = redove as IReadOnlyCollection<CategorySaleLine> ?? redove.ToList();

        return new CategorySums(
            spisak.Sum(red => red.Broyki),
            spisak.Sum(red => red.Chisto),
            spisak.Select(red => red.ProductKey).Distinct(StringComparer.Ordinal).Count(),
            spisak.Select(red => red.OrderId).Distinct().Count());
    }
}
