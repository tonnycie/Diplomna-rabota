namespace Pero.Domain.Taxes;

/// <summary>
/// Видът на фирмата — низ, не число (като `ProductStatus` в дневника): число
/// в колоната прави справката и дневника нечетими, а вмъкната стойност тихо
/// сменя значението на записаните.
/// </summary>
public static class LegalForms
{
    /// <summary>ЕООД, ООД, АД: данък върху печалбата и данък върху дивидента.</summary>
    public const string Firma = "Company";

    /// <summary>Едноличен търговец: дивидент няма — печалбата е доход на човека.</summary>
    public const string Et = "SoleTrader";

    public static readonly IReadOnlyList<string> Vsichki = [Firma, Et];

    public static bool Poznat(string? vid) =>
        vid is not null && Vsichki.Contains(vid, StringComparer.Ordinal);
}

/// <summary>Ставките за една година.</summary>
/// <param name="ProfitRate">Данъкът върху печалбата — десетична дроб (`0.10`), не проценти.</param>
/// <param name="DividendRate">Данъкът върху дивидента; при ЕТ не се ползва.</param>
/// <param name="IsDefault">
/// Годината няма свой запис: ставките са взети от по-ранна година или от
/// подразбирането. Екранът го казва, за да не изглежда измисленото като записано.
/// </param>
public readonly record struct TaxYearRates(
    int Year,
    string LegalForm,
    decimal ProfitRate,
    decimal DividendRate,
    bool IsDefault = false);

/// <summary>
/// Кои ставки важат за година (Р322, Р323).
///
/// **По години, не една настройка:** новата ставка не бива да прекроява старите
/// справки. Справката за 2026, гледана през 2028, трябва да казва данъка от 2026.
/// </summary>
public static class TaxYearRules
{
    public const int PurvaGodina = 2000;
    public const int PoslednaGodina = 2100;

    /// <summary>Четири знака след запетаята: колоната е `decimal(6,4)` — 9,5% е `0.0950`.</summary>
    public const int ZnaciNaStavkata = 4;

    /// <summary>Подразбирането за година без запис (решение 10): фирма, 10% и 5%.</summary>
    public static TaxYearRates PoPodrazbirane(int godina) =>
        new(godina, LegalForms.Firma, 0.10m, 0.05m, IsDefault: true);

    /// <summary>
    /// Записът за годината, иначе най-близката ПО-РАННА година, иначе
    /// подразбирането. По-късна година не важи назад: ставка, въведена за 2027,
    /// не бива да смени данъка на 2026.
    /// </summary>
    public static TaxYearRates Za(IEnumerable<TaxYearRates> zapisi, int godina)
    {
        TaxYearRates? nay = null;

        foreach (var zapis in zapisi)
        {
            if (zapis.Year == godina)
            {
                return zapis with { IsDefault = false };
            }

            if (zapis.Year < godina && (nay is null || zapis.Year > nay.Value.Year))
            {
                nay = zapis;
            }
        }

        return nay is { } predishna
            ? predishna with { Year = godina, IsDefault = true }
            : PoPodrazbirane(godina);
    }

    /// <summary>От нула до под едно (100% данък е грешка, не ставка), до четири знака.</summary>
    public static bool ValidnaStavka(decimal stavka) =>
        stavka >= 0m && stavka < 1m && decimal.Round(stavka, ZnaciNaStavkata) == stavka;

    public static bool ValidnaGodina(int godina) =>
        godina is >= PurvaGodina and <= PoslednaGodina;
}
