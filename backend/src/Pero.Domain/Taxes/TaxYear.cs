namespace Pero.Domain.Taxes;

/// <summary>
/// Данъчните ставки на една календарна година (Р322).
///
/// Ключът е самата година: две записа за една година нямат смисъл, а „коя е
/// 2027“ е въпросът, който справката задава. Ред по година, а не една настройка,
/// за да не прекроява новата ставка старите справки.
///
/// Не е `IAuditable`: услугата пише изричен ред в дневника (`tax.year_changed`,
/// `tax.year_deleted`) с предишната и новата стойност, и автоматичният запис
/// би го удвоил.
/// </summary>
public class TaxYear
{
    public int Year { get; set; }

    /// <summary>`LegalForms.Firma` или `LegalForms.Et`.</summary>
    public string LegalForm { get; set; } = LegalForms.Firma;

    /// <summary>Данъкът върху печалбата — десетична дроб (`0.10`), не проценти (Р324).</summary>
    public decimal ProfitRate { get; set; }

    /// <summary>Данъкът върху дивидента; при ЕТ не се ползва.</summary>
    public decimal DividendRate { get; set; }
}
