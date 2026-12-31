using Pero.Domain.Common;
using Pero.Domain.Reports;

namespace Pero.Application.Reports;

/// <summary>Отказ за избора на справката: кодът `report.…` и текстът към човека.</summary>
public sealed record ReportError(string Code, string Text);

/// <summary>
/// Изборът на период и сравнение, общ за всички справки в „Анализи“
/// (задача „Анализи → Приходи“, Етап 1).
///
/// Статичен, а не услуга: `ProductReportService` се създава направо в теста за
/// броя SQL заявки и конструкторът му не бива да расте. Отказите са тук, а не
/// във валидатор — кодът `report.…` трябва да стигне до екрана, а
/// `ValidationFilter` би го направил общия `validation_failed`.
/// </summary>
/// <param name="Today">Българският „днес“, от който е смятан периодът.</param>
/// <param name="Preset">Кодът на периода, с подразбирането вместо празно.</param>
/// <param name="Error">`null`, когато изборът е верен.</param>
public sealed record ReportSelection(
    DateOnly Today,
    string Preset,
    Period Period,
    Period Comparison,
    ReportError? Error)
{
    /// <summary>
    /// Параметрите към период и сравнение. Редът на проверките е договорът
    /// на „Продукти“: период, дължина, сравнение.
    /// </summary>
    public static ReportSelection Resolve(
        string? preset,
        DateOnly? from,
        DateOnly? to,
        string? compare,
        DateOnly today)
    {
        var kod = string.IsNullOrWhiteSpace(preset) ? ReportPreset.PoPodrazbirane : preset;
        var sravnenie = string.IsNullOrWhiteSpace(compare) ? ReportComparison.PoPodrazbirane : compare;

        ReportSelection Otkaz(string kodNaOtkaza, string tekst) =>
            new(today, kod, default, default, new ReportError(kodNaOtkaza, tekst));

        if (!ReportPreset.Poznat(kod))
        {
            return Otkaz("report.invalid_period", "Непознат период.");
        }

        Period period;

        if (kod == ReportPreset.Personalen)
        {
            if (from is not { } ot || to is not { } doKoga)
            {
                return Otkaz("report.invalid_period", "Избери начална и крайна дата.");
            }

            if (ot > doKoga)
            {
                return Otkaz("report.invalid_period", "Началната дата е след крайната.");
            }

            if (doKoga > today)
            {
                return Otkaz("report.invalid_period", "Периодът не може да завършва след днешния ден.");
            }

            period = new Period(ot, doKoga);
        }
        else
        {
            period = ReportPreset.Obhvat(kod, today)!.Value;
        }

        if (period.Dni > ReportPeriod.MaksimalniDni)
        {
            return Otkaz("report.period_too_long", $"Избери период до {ReportPeriod.MaksimalniDni} дни.");
        }

        if (!ReportComparison.Poznato(sravnenie))
        {
            return Otkaz(
                "report.unknown_comparison",
                "Непознато сравнение. Възможните са „period“ (предходен период) и „year“ (предходна година).");
        }

        return new ReportSelection(today, kod, period, ReportPreset.Sravnenie(kod, period, sravnenie), null);
    }

    /// <summary>От полунощ на първия ден до полунощ след последния, по българско време, в UTC.</summary>
    public static (DateTimeOffset From, DateTimeOffset To) UtcBounds(Period period) =>
        (ShopTime.StartOfDay(period.Ot), ShopTime.StartOfDay(period.Do.AddDays(1)));
}
