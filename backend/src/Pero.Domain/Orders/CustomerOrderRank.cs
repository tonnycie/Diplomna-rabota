namespace Pero.Domain.Orders;

/// <summary>Поръчка, сведена до онова, което номерът ѝ иска.</summary>
/// <param name="Moment">Кога е поръчката (UTC).</param>
public readonly record struct CustomerOrder(Guid Id, string Email, DateTimeOffset Moment);

/// <summary>
/// Коя поред е поръчката за имейла си (задача „Анализи → четири справки“,
/// 2.1, решение 1) — за „Тип на клиента“ КЪМ ДЕНЯ НА ПОРЪЧКАТА.
///
/// Януарската първа поръчка на Иван е „нова“ и остава такава завинаги: номерът
/// ѝ зависи само от по-ранните му поръчки, а по-късна не го мести. Иначе
/// справката за януари би се променяла със задна дата.
///
/// Кои поръчки влизат, решава заявката (Р234: без отказаните и кошчето, с
/// върнатите — човекът вече е купувал). Тук е само номерирането.
/// </summary>
public static class CustomerOrderRank
{
    /// <summary>
    /// Номерът на всяка поръчка за нейния имейл, от 1. Подредбата е по момент, а
    /// при равен — по ид, сравнено В ПАМЕТТА: SQL Server подрежда
    /// `uniqueidentifier` другояче и две заявки не биха дали един номер.
    /// Имейлът е без значение на главни и малки букви: `Maria@` и `maria@` са
    /// един човек, както в базата (сортировката ѝ не ги различава).
    /// </summary>
    public static IReadOnlyDictionary<Guid, int> Poredni(IEnumerable<CustomerOrder> porachki)
    {
        var nomera = new Dictionary<Guid, int>();

        foreach (var klient in porachki.GroupBy(porachka => porachka.Email.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            var nomer = 0;

            foreach (var porachka in klient.OrderBy(porachka => porachka.Moment).ThenBy(porachka => porachka.Id))
            {
                nomera[porachka.Id] = ++nomer;
            }
        }

        return nomera;
    }

    /// <summary>Типът по номера — праговете на `CustomerCategory` (Р234).</summary>
    public static string Vid(int nomer) => CustomerCategory.Ot(nomer);
}
