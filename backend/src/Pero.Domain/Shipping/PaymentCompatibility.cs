namespace Pero.Domain.Shipping;

/// <summary>
/// Кодовете на методите, които магазинът познава по име.
///
/// Кодът, не ид-то, е онова, по което правилата се допитват: правило, писано
/// срещу ид от базата, се чупи при пресъздаване на реда, а кодът оцелява.
/// </summary>
public static class ShippingCodes
{
    public const string DoOfis = "office";
    public const string DoAdres = "address";
    public const string DoAvtomat = "locker";
}

public static class PaymentCodes
{
    public const string NalozhenPlatezh = "cod";
    public const string BankovPrevod = "bank";
    public const string Karta = "card";
}

/// <summary>
/// Кой начин на плащане върви с кой метод на доставка (решение Р117).
///
/// В ДОМЕЙНА, не в базата: „наложен платеж не върви при доставка до автомат“ е
/// свойство на механизма — автоматът не приема пари — а не търговски избор.
/// Настройка би позволила съчетание, което куриерът отказва на гишето, а
/// клиентът вече е натиснал „Завърши поръчката“.
/// </summary>
public static class PaymentCompatibility
{
    /// <summary>
    /// Върви ли този начин на плащане с този метод на доставка.
    ///
    /// Непознат код се приема за СЪВМЕСТИМ. Търговец, който добави четвърти
    /// метод, не бива да открие, че нито едно плащане не работи с него —
    /// правилото знае само забраните, които може да докаже.
    /// </summary>
    public static bool Varvi(string plashtane, string dostavka) =>
        !(plashtane == PaymentCodes.NalozhenPlatezh && dostavka == ShippingCodes.DoAvtomat);

    /// <summary>
    /// Защо не върви — за съобщението до клиента. Null, когато върви.
    /// </summary>
    public static string? Prichina(string plashtane, string dostavka) =>
        Varvi(plashtane, dostavka)
            ? null
            : "Автоматът не приема пари в брой. Избери друг начин на плащане или доставка до офис.";
}
