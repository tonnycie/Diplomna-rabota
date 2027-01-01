using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Common;
using Pero.Domain.Orders;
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
/// <param name="Comparison">
/// `null` значи „без сравнение“: „От началото“ няма с какво да се сравни,
/// защото преди първата поръчка няма нищо (задача „Анализи → От началото“,
/// решение 2).
/// </param>
/// <param name="Error">`null`, когато изборът е верен.</param>
public sealed record ReportSelection(
    DateOnly Today,
    string Preset,
    Period Period,
    Period? Comparison,
    ReportError? Error)
{
    /// <summary>
    /// Параметрите към период и сравнение. Редът на проверките е договорът
    /// на „Продукти“: период, дължина, сравнение.
    /// </summary>
    /// <param name="parvaPorachka">
    /// Българският ден на първата поръчка — само за „От началото“, иначе не се
    /// гледа. Без него „От началото“ е днешният ден (магазин без поръчки).
    /// </param>
    public static ReportSelection Resolve(
        string? preset,
        DateOnly? from,
        DateOnly? to,
        string? compare,
        DateOnly today,
        DateOnly? parvaPorachka = null)
    {
        var kod = string.IsNullOrWhiteSpace(preset) ? ReportPreset.PoPodrazbirane : preset;
        var sravnenie = string.IsNullOrWhiteSpace(compare) ? ReportComparison.PoPodrazbirane : compare;

        ReportSelection Otkaz(string kodNaOtkaza, string tekst) =>
            new(today, kod, default, null, new ReportError(kodNaOtkaza, tekst));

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
        else if (kod == ReportPreset.OtNachaloto)
        {
            period = ReportPreset.NachaloDoDnes(parvaPorachka, today);
        }
        else
        {
            period = ReportPreset.Obhvat(kod, today)!.Value;
        }

        // Таванът е за „Персонален“ (и готовите, които са далеч под него);
        // „От началото“ е цялата история и таван няма (решение 3).
        if (kod != ReportPreset.OtNachaloto && period.Dni > ReportPeriod.MaksimalniDni)
        {
            return Otkaz("report.period_too_long", "Избери период до 10 години.");
        }

        // Сравнението се проверява и при „От началото“: сгрешената стойност е
        // грешка, дори когато после не се ползва.
        if (!ReportComparison.Poznato(sravnenie))
        {
            return Otkaz(
                "report.unknown_comparison",
                "Непознато сравнение. Възможните са „period“ (предходен период) и „year“ (предходна година).");
        }

        Period? sasSravnenie = kod == ReportPreset.OtNachaloto
            ? null
            : ReportPreset.Sravnenie(kod, period, sravnenie);

        return new ReportSelection(today, kod, period, sasSravnenie, null);
    }

    /// <summary>
    /// Като <see cref="Resolve"/>, но при „От началото“ първо пита базата за
    /// първата поръчка; другите периоди не пращат заявка. Двете справки ползват
    /// това, за да имат ЕДНО начало, и при филтър по продукт.
    /// </summary>
    public static async Task<ReportSelection> ResolveAsync(
        IPeroDbContext context,
        string? preset,
        DateOnly? from,
        DateOnly? to,
        string? compare,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        DateOnly? parvaPorachka = null;

        if (preset == ReportPreset.OtNachaloto)
        {
            parvaPorachka = await ParvaPorachkaAsync(context, cancellationToken);
        }

        return Resolve(preset, from, to, compare, today, parvaPorachka);
    }

    /// <summary>От полунощ на първия ден до полунощ след последния, по българско време, в UTC.</summary>
    public static (DateTimeOffset From, DateTimeOffset To) UtcBounds(Period period) =>
        (ShopTime.StartOfDay(period.Ot), ShopTime.StartOfDay(period.Do.AddDays(1)));

    /// <summary>
    /// Поръчките в периода или в сравнението — условието на заявката, общо за
    /// справките. Без сравнение („От началото“, таблицата, файлът) чете само
    /// периода.
    /// </summary>
    public static IQueryable<Order> VPeriodaIliSravnenieto(
        IQueryable<Order> porachki,
        Period period,
        Period? sravnenie)
    {
        var (ot1, do1) = UtcBounds(period);

        if (sravnenie is not { } s)
        {
            return porachki.Where(porachka => porachka.CreatedAt >= ot1 && porachka.CreatedAt < do1);
        }

        var (ot2, do2) = UtcBounds(s);

        return porachki.Where(porachka =>
            (porachka.CreatedAt >= ot1 && porachka.CreatedAt < do1)
            || (porachka.CreatedAt >= ot2 && porachka.CreatedAt < do2));
    }

    /// <summary>
    /// Денят на първата поръчка по правилото на „Приходи“ (решение 1): без
    /// отказаните и кошчето, с върнатите, с поне един ред — поръчка без редове
    /// не се вижда в нито една справка и не бива да мести началото. Една
    /// заявка; индекс по `Orders.CreatedAt` има.
    /// </summary>
    private static async Task<DateOnly?> ParvaPorachkaAsync(
        IPeroDbContext context,
        CancellationToken cancellationToken)
    {
        var moment = await context.Orders
            .AsNoTracking()
            .Where(RevenueOrders.ZaPrihodi)
            .Where(porachka => porachka.Items.Any())
            .MinAsync(porachka => (DateTimeOffset?)porachka.CreatedAt, cancellationToken);

        return moment is { } nyakoga ? ShopTime.DateOf(nyakoga) : null;
    }
}
