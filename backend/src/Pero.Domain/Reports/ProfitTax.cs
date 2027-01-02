using Pero.Domain.Common;
using Pero.Domain.Taxes;

namespace Pero.Domain.Reports;

/// <summary>Данъците на една календарна година в периода.</summary>
/// <param name="Profit">Печалбата преди данъци на поръчките от годината, които са в периода.</param>
/// <param name="IsDefault">Годината няма свой запис в „Данъци“ (<see cref="TaxYearRates.IsDefault"/>).</param>
public readonly record struct YearTax(
    int Year,
    string LegalForm,
    decimal Profit,
    decimal ProfitRate,
    decimal ProfitTax,
    decimal DividendRate,
    decimal DividendTax,
    bool IsDefault);

/// <param name="Years">По един ред на всяка календарна година, която периодът докосва.</param>
/// <param name="Left">Печалбата минус двата данъка — „Остава“.</param>
public readonly record struct ProfitTaxFacts(
    IReadOnlyList<YearTax> Years,
    decimal ProfitTax,
    decimal DividendTax,
    decimal Left);

/// <summary>
/// Ориентировъчният данък върху печалбата за избрания период (2.7, Р328).
///
/// **Върху печалбата за целия период, по календарни години — не сбор от
/// редовете на таблицата.** Данъкът е върху годишната печалба: ден на загуба
/// не връща данък, а печалба от 10 000 € не се облага по-малко, защото е
/// разпръсната в 300 дни. Затова данъкът няма стойност по дни и не е карта.
///
/// Година на загуба дава данък нула, не отрицателен. Пренасяне на загуби няма
/// (извън обхвата): 2027 не се облага по-малко заради загубата на 2026.
///
/// Наем, заплати и реклама не влизат (Р329) — числото е ориентир, не декларация.
/// </summary>
public static class ProfitTax
{
    /// <summary>
    /// Данъците за периода. Поръчката е в годината на българския си ден
    /// (`ShopTime.DateOf`): 31.12 в 23:30 UTC е вече 1 януари в София.
    /// </summary>
    public static ProfitTaxFacts Smetni(
        IEnumerable<ProfitLine> porachki,
        Period period,
        IReadOnlyCollection<TaxYearRates> zapisi)
    {
        var poGodini = new Dictionary<int, decimal>();

        for (var godina = period.Ot.Year; godina <= period.Do.Year; godina++)
        {
            poGodini[godina] = 0m;
        }

        foreach (var porachka in porachki)
        {
            var den = ShopTime.DateOf(porachka.Moment);

            if (den >= period.Ot && den <= period.Do)
            {
                poGodini[den.Year] += porachka.Sumi.Profit;
            }
        }

        var godini = poGodini
            .OrderBy(red => red.Key)
            .Select(red => ZaGodina(red.Value, TaxYearRules.Za(zapisi, red.Key)))
            .ToList();

        var pechalba = godini.Sum(red => red.Profit);
        var danak = godini.Sum(red => red.ProfitTax);
        var dividend = godini.Sum(red => red.DividendTax);

        return new ProfitTaxFacts(godini, danak, dividend, pechalba - danak - dividend);
    }

    /// <summary>
    /// Една година: `данък = max(0, печалба) × ставката`, `дивидент = (max(0,
    /// печалба) − данък) × ставката за дивидент`, всяко до стотинка навън от
    /// нулата. Дивидентът е „ако изтеглиш цялата печалба“; при ЕТ дивидент няма.
    /// </summary>
    public static YearTax ZaGodina(decimal pechalba, TaxYearRates stavki)
    {
        var oblagaema = Math.Max(0m, pechalba);
        var danak = Math.Round(oblagaema * stavki.ProfitRate, 2, MidpointRounding.AwayFromZero);
        var dividend = stavki.LegalForm == LegalForms.Et
            ? 0m
            : Math.Round((oblagaema - danak) * stavki.DividendRate, 2, MidpointRounding.AwayFromZero);

        return new YearTax(
            stavki.Year,
            stavki.LegalForm,
            pechalba,
            stavki.ProfitRate,
            danak,
            stavki.LegalForm == LegalForms.Et ? 0m : stavki.DividendRate,
            dividend,
            stavki.IsDefault);
    }
}
