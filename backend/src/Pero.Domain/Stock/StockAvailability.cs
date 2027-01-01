using System.Linq.Expressions;
using Pero.Domain.Carts;
using Pero.Domain.Catalog;

namespace Pero.Domain.Stock;

/// <summary>Наличността на един вариант, сведена до това, което правилото иска.</summary>
/// <param name="TrackStock">Следят ли се бройките.</param>
/// <param name="Stock">Числото за продажба. Без следене е останало отпреди и не значи нищо.</param>
/// <param name="LowStockThreshold">Прагът; `null` значи „без предупреждение“.</param>
/// <param name="StockStatus">Решава само когато бройките не се следят.</param>
public readonly record struct StockFacts(
    bool TrackStock,
    int Stock,
    int? LowStockThreshold,
    StockStatus StockStatus)
{
    public static StockFacts Of(ProductVariant variant) =>
        new(variant.TrackStock, variant.Stock, variant.LowStockThreshold, variant.StockStatus);
}

/// <summary>Състоянието за кутията „Наличност“. Низ, както всичко изброимо в API-то.</summary>
public static class StockState
{
    public const string InStock = "InStock";

    /// <summary>„На привършване“: купува се, но е под прага си.</summary>
    public const string Low = "Low";

    public const string OutOfStock = "OutOfStock";
}

/// <summary>
/// Може ли да се купи и най-много колко (Р207).
///
/// Каталогът, продуктовата страница, количката, поръчката, данните за Google и
/// панелът питат тук, а не `Stock`: то е число само при следен вариант. Всяко
/// правило за заявките стои до функцията, която казва същото за вече прочетен
/// ред, а тест сравнява двете през всички съчетания.
/// </summary>
public static class StockAvailability
{
    /// <summary>
    /// „Може да се купи“ за заявките към базата. Във вложена колекция влиза с
    /// `AsQueryable()`; без него EF не го превежда.
    /// </summary>
    public static readonly Expression<Func<ProductVariant, bool>> ZaProdazhba =
        variant => variant.TrackStock
            ? variant.Stock > 0
            : variant.StockStatus == StockStatus.InStock;

    /// <summary>
    /// „Не може да се купи“ за заявките: обратното на горното, сметнато от него,
    /// за да не могат да се разминат.
    /// </summary>
    public static readonly Expression<Func<ProductVariant, bool>> Neprodavaem =
        Expression.Lambda<Func<ProductVariant, bool>>(
            Expression.Not(ZaProdazhba.Body), ZaProdazhba.Parameters);

    /// <summary>„Под прага си“ за заявките. Без следене няма праг.</summary>
    public static readonly Expression<Func<ProductVariant, bool>> PodPragaSi =
        variant => variant.TrackStock
            && variant.LowStockThreshold != null
            && variant.Stock <= variant.LowStockThreshold;

    /// <summary>„Стига за толкова“: условието, с което поръчката сваля бройките.</summary>
    public static Expression<Func<ProductVariant, bool>> StigaZa(int kolichestvo) =>
        variant => variant.TrackStock
            ? variant.Stock >= kolichestvo
            : variant.StockStatus == StockStatus.InStock;

    public static bool MozheDaSeKupi(StockFacts fakti) => Stiga(fakti, 1);

    public static bool Stiga(StockFacts fakti, int kolichestvo) =>
        fakti.TrackStock
            ? fakti.Stock >= kolichestvo
            : fakti.StockStatus == StockStatus.InStock;

    /// <summary>Колко най-много може да се сложи на един ред в количката.</summary>
    public static int NayMnogo(StockFacts fakti)
    {
        if (!MozheDaSeKupi(fakti))
        {
            return 0;
        }

        return fakti.TrackStock
            ? Math.Min(fakti.Stock, CartLimits.MaksimumKolichestvoNaRed)
            : CartLimits.MaksimumKolichestvoNaRed;
    }

    /// <summary>
    /// Под прага си, нулата включително: това е въпросът „трябва ли да се
    /// поръча още“, за склада и за дневното писмо.
    /// </summary>
    public static bool PodPraga(StockFacts fakti) =>
        fakti.TrackStock
        && LowStock.PodPraga(new NalichnostFakti(null, fakti.Stock, fakti.LowStockThreshold));

    /// <summary>„Последни бройки“ в магазина: под прага, но още се купува.</summary>
    public static bool PosledniBroyki(StockFacts fakti) =>
        MozheDaSeKupi(fakti) && PodPraga(fakti);

    /// <summary>
    /// Числото, което може да се покаже. Без следене старото остава в базата, за
    /// да излиза сметката на книгата, но не излиза никъде.
    /// </summary>
    public static int Pokazano(StockFacts fakti) => fakti.TrackStock ? fakti.Stock : 0;

    /// <summary>Едно от <see cref="StockState"/>.</summary>
    public static string Sastoyanie(StockFacts fakti)
    {
        if (!MozheDaSeKupi(fakti))
        {
            return StockState.OutOfStock;
        }

        return PodPraga(fakti) ? StockState.Low : StockState.InStock;
    }

    /// <summary>
    /// Състоянието на целия продукт по вариантите му — кутията „Наличност“ и
    /// „Анализи → Вариации“. Изчерпан е, когато нищо не може да се купи; на
    /// привършване, щом поне един вариант е под прага си. Без варианти —
    /// изчерпан: нищо не може да се купи.
    /// </summary>
    public static string SastoyanieNaProdukta(IReadOnlyCollection<StockFacts> varianti)
    {
        if (!varianti.Any(MozheDaSeKupi))
        {
            return StockState.OutOfStock;
        }

        return varianti.Any(PodPraga) ? StockState.Low : StockState.InStock;
    }

    /// <summary>
    /// Кои от вариантите в употреба се броят за целия продукт — в кутията
    /// „Наличност“ и в „Анализи“: единственият се брои и изключен (табът
    /// „Инвентар“ показва точно него), а от няколко — активните.
    /// </summary>
    public static IReadOnlyList<T> Broeni<T>(IReadOnlyList<T> vUpotreba, Func<T, bool> aktiven) =>
        vUpotreba.Count == 1 ? vUpotreba : vUpotreba.Where(aktiven).ToList();

    /// <summary>
    /// Бройката на продукта за същите варианти като <see cref="SastoyanieNaProdukta"/>:
    /// сборът на следените. Без следен вариант — „Не се следи“; без броени
    /// варианти — „следи се“ с нула, както кутията „Наличност“.
    /// </summary>
    public static (bool Sledi, int Broy) BroykaNaProdukta(IReadOnlyCollection<StockFacts> broeni)
    {
        var sledeni = broeni.Where(variant => variant.TrackStock).ToList();

        return (sledeni.Count > 0 || broeni.Count == 0, sledeni.Sum(variant => variant.Stock));
    }
}
