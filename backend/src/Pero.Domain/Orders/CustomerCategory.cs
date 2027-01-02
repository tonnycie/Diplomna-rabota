namespace Pero.Domain.Orders;

/// <summary>
/// Категорията на купувача по броя му поръчки (Р234).
///
/// Брои се по ИМЕЙЛ, не по профил: гостът няма профил, а е същият човек.
/// Кои поръчки влизат в броя, решава заявката (без „Отказана“ и без
/// кошчето) — тук е само правилото за праговете, като чиста функция с
/// тестове по границите.
///
/// Английски низове, както `OrderStatus`: екранът ги превежда („нов“,
/// „връщащ се“, „редовен“), а отчетите и дневникът остават четими.
/// </summary>
public static class CustomerCategory
{
    public const string New = "New";

    public const string Returning = "Returning";

    public const string Regular = "Regular";

    /// <summary>
    /// 1 → нов, 2–4 → връщащ се, ≥5 → редовен. Нула също е „нов“: ред,
    /// чиято собствена поръчка е отказана, няма друг смислен етикет.
    /// </summary>
    public static string Ot(int broyPorachki) => broyPorachki switch
    {
        <= 1 => New,
        <= 4 => Returning,
        _ => Regular,
    };
}
