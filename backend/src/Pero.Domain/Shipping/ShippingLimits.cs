using System.Text.RegularExpressions;

namespace Pero.Domain.Shipping;

/// <summary>
/// Какво приемат методите на доставка и начините на плащане (Р238).
///
/// Таваните са на едно място, защото ги четат три читателя: валидаторът на
/// сървъра, екранът в панела (същите числа в своя файл) и тестовете. Голо
/// число във валидатор се разминава с екрана при първата промяна.
///
/// Всеки таван има и причина извън вкуса: срокът от 90 работни дни е най-
/// далечната дата, която сметката може да изпише, без `DateOnly` да излезе
/// извън обхвата (Н5); текстовите са дължините на колоните в базата, иначе
/// записът пада чак там, като 500 (Н6).
/// </summary>
public static partial class ShippingLimits
{
    public const int KodMaks = 40;
    public const int ImeMaks = 120;
    public const int OpisanieMaks = 300;
    public const int PrevozvachMaks = 60;

    public const decimal CenaMaks = 999.99m;

    /// <summary>И за своя праг на метода, и за общия праг на магазина.</summary>
    public const decimal PragMaks = 10_000m;

    public const int SrokMaks = 90;
    public const int PodredbaMaks = 9999;

    /// <summary>Стотинки: две цифри след запетаята, колкото пази базата.</summary>
    public const int ZnaciSledZapetayata = 2;

    /// <summary>
    /// Кодът, какъвто се пази: без интервали в краищата и с малки букви.
    /// Нормализира се ПРЕДИ проверката — „ OFFICE “ е кодът `office`, не грешка.
    /// </summary>
    public static string Kod(string? surov) => (surov ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>Латински букви, цифри и тире; първият знак е буква или цифра.</summary>
    public static bool KodatEVaren(string normaliziran) =>
        normaliziran.Length <= KodMaks && FormaNaKoda().IsMatch(normaliziran);

    /// <summary>
    /// До две цифри след запетаята. `1.999` е въведено число, което базата би
    /// закръглила мълчаливо до `2.00` — тоест друга цена от написаната.
    /// </summary>
    public static bool DoDvaZnaka(decimal chislo) =>
        decimal.Round(chislo, ZnaciSledZapetayata) == chislo;

    [GeneratedRegex("^[a-z0-9][a-z0-9-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex FormaNaKoda();
}
