using System.Linq.Expressions;
using Pero.Domain.Orders;

namespace Pero.Domain.Reports;

/// <summary>
/// Коя поръчка е приход (решение Р160).
///
/// Три услуги задават един и същ въпрос — таблото, отчетите и обобщението на
/// клиента. Ако всяка си го отговори сама, рано или късно едната ще брои
/// върнатите, а другата не, и двата екрана ще показват различен оборот за
/// един и същ месец. Числото, което се разминава само със себе си, е
/// по-лошо от липсващото: липсващото си личи.
///
/// Правилото е: **всичко освен отказаното и върнатото**, по **датата на
/// поръчката**. Новата поръчка влиза веднага, макар да не е платена: тя е
/// продажба, която магазинът е поел. Банковият превод постъпва след дни, а
/// наложеният платеж — след седмица; отчет по дата на ПЛАЩАНЕ би показал
/// петък като празен ден, а другия петък — като двоен.
/// </summary>
public static class RevenueOrders
{
    /// <summary>
    /// Състоянията, които НЕ влизат. Изброени са изключенията, не приходните:
    /// така новото състояние, което някой ден се добави, по подразбиране ще
    /// брои за приход — а това е вярното подразбиране, защото всяко състояние
    /// между „нова“ и „доставена“ е продажба в движение.
    /// </summary>
    public static readonly string[] Izklyucheni =
    [
        OrderStatus.Otkazana,
        OrderStatus.Vrasteno,
    ];

    public static bool Broi(string sastoyanie) =>
        !Izklyucheni.Contains(sastoyanie, StringComparer.Ordinal);

    /// <summary>
    /// Правилото за заявките към базата (задача „Анализи“, решение 4): Р160 и
    /// БЕЗ поръчките в кошчето. Кошчето е скриване (Р232) — поръчка се вижда
    /// или навсякъде, или никъде, а продажба, която не се вижда в списъка, не
    /// бива да се брои в анализите. Стои до <see cref="Broi(string)"/> по образеца
    /// на `StockAvailability.ZaProdazhba`, за да не се разминат двете.
    /// </summary>
    public static readonly Expression<Func<Order, bool>> ZaZayavka =
        porachka => !Izklyucheni.Contains(porachka.Status) && porachka.TrashedAt == null;

    /// <summary>Същото като <see cref="ZaZayavka"/>, за вече прочетена поръчка.</summary>
    public static bool Broi(string sastoyanie, DateTimeOffset? vKoshchetoOt) =>
        Broi(sastoyanie) && vKoshchetoOt is null;

    /// <summary>
    /// Правилото на „Приходи“ (задача „Анализи → Приходи“, 2.4): без отказаните
    /// и без кошчето, но С ВЪРНАТИТЕ — те се виждат като „Върнати“ в деня на
    /// поръчката. Отказаната не е била продажба; върнатата е била и е отменена,
    /// а собственикът трябва да вижда и двете страни.
    /// </summary>
    public static readonly Expression<Func<Order, bool>> ZaPrihodi =
        porachka => porachka.Status != OrderStatus.Otkazana && porachka.TrashedAt == null;

    /// <summary>
    /// Върната ли е поръчката за „Приходи“: само състоянието „Върната“ (Р261).
    /// „Върнати пари“ в плащането е отделно поле и не се гледа — пари без
    /// върната стока не правят продажбата върната.
    /// </summary>
    public static bool EVarnata(string sastoyanie) =>
        string.Equals(sastoyanie, OrderStatus.Vrasteno, StringComparison.Ordinal);

    /// <summary>Същото като <see cref="ZaPrihodi"/>, за вече прочетена поръчка.</summary>
    public static bool ZaPrihodiBroi(string sastoyanie, DateTimeOffset? vKoshchetoOt) =>
        sastoyanie != OrderStatus.Otkazana && vKoshchetoOt is null;

    /// <summary>
    /// Средната поръчка. Отделно от деленето на място, защото нула поръчки
    /// е редовно състояние за тих ден, а не особен случай за гледане. Правилото
    /// е общото на средните в „Анализи“ (`ReportAverage`), с два знака.
    /// </summary>
    public static decimal Sredna(decimal oborot, int porachki) =>
        ReportAverage.Smetni(oborot, porachki, ReportAverage.ZnaciZaPari).Pokazana;
}
