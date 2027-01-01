using System.Globalization;

namespace Pero.Domain.Reports;

/// <summary>Ред от поръчка за списъка „Продукти“ в „Анализи → Поръчки“.</summary>
/// <param name="Klyuch">Ключът на продукта в справките (ид или име и код).</param>
/// <param name="Ime">Името от поръчката (Р122).</param>
/// <param name="Stoynost">Чистата стойност на реда — решава подредбата.</param>
public readonly record struct OrderProductLine(string Klyuch, string Ime, int Broyki, decimal Stoynost);

public readonly record struct OrderProduct(string Ime, int Broyki);

/// <summary>
/// Продуктите на една поръчка (задача „Анализи → четири справки“, 2.6).
///
/// Гравирането е част от реда (Р98): една писалка с два различни надписа е на
/// ДВА реда в поръчката. Без сливането „Продукти“ би показало „Писалка … +1
/// повече“ за един продукт. Редовете с един ключ стават един запис със сбора на
/// бройките, подредени по стойност низходящо, при равенство — по име.
/// </summary>
public static class OrderProducts
{
    private static readonly CompareInfo Balgarski = CultureInfo.GetCultureInfo("bg-BG").CompareInfo;

    public static IReadOnlyList<OrderProduct> Saberi(IEnumerable<OrderProductLine> redove)
    {
        var sabrani = redove
            .GroupBy(red => red.Klyuch, StringComparer.Ordinal)
            .Select(grupa => (
                Ime: grupa.First().Ime,
                Broyki: grupa.Sum(red => red.Broyki),
                Stoynost: grupa.Sum(red => red.Stoynost)))
            .ToList();

        sabrani.Sort((a, b) =>
        {
            var stoynost = b.Stoynost.CompareTo(a.Stoynost);

            return stoynost != 0 ? stoynost : Balgarski.Compare(a.Ime, b.Ime, CompareOptions.IgnoreCase);
        });

        return sabrani.Select(zapis => new OrderProduct(zapis.Ime, zapis.Broyki)).ToList();
    }
}
