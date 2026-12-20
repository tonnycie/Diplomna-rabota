namespace Pero.Domain.Settings;

/// <summary>
/// Ключовете на търговските настройки в `SiteSettings` (Етап 10).
///
/// Трето пространство до `Site.` (данните за магазина, Етап 0) и `Seo.`
/// (Етап 6). Разделението не е подредба заради подредбата: `/api/settings/public`
/// връща `Site.` по разрешителен списък и нищо друго, значи настройка, сложена
/// под грешен префикс, или изтича публично, или не стига до хедъра.
///
/// Тук влиза онова, което е ТЪРГОВСКИ избор и се сменя от екран. Границите на
/// механизма (колко реда побира количката, колко живее тя) са в
/// <c>CartLimits</c> и не са настройки: настройка значи, че някой може да я
/// смени, а количка с хиляда реда не е търговско решение, а счупен екран.
/// </summary>
public static class ShopSettingKeys
{
    public const string Prefiks = "Shop.";

    /// <summary>
    /// Прагът за безплатна доставка, в евро (решение Р101). Нула изключва
    /// прага — тогава лентата изобщо не се показва.
    ///
    /// Пази се като низ с точка за десетичен знак, както всички числови
    /// настройки: `SiteSettings` е ключ–стойност и `FreeShipping.OtNastroyka`
    /// чете с `InvariantCulture`, за да не зависи прагът от езика на сървъра.
    /// </summary>
    public const string PragBezplatnaDostavka = "Shop.FreeShippingThreshold";

    /// <summary>
    /// Ставката на ДДС като ДЕСЕТИЧНА ДРОБ („0.20“), не като проценти
    /// (Етап 11, Р110). „20“ и „0.20“ се разминават двайсеткратно, а грешката
    /// се вижда чак във фактурата — затова `VatBreakdown.OtNastroyka` отказва
    /// всичко над единица.
    /// </summary>
    public const string StavkaDDS = "Shop.VatRate";

    /// <summary>
    /// След кой час поръчката тръгва на следващия работен ден (Р108).
    /// Цяло число от 0 до 23; „16“ значи „до 15:59 включително тръгва днес“.
    /// </summary>
    public const string ChasNaPriklyuchvane = "Shop.CutOffHour";

    /// <summary>
    /// Данните за банковия превод, пращани с писмото за поръчката (Р118).
    /// Отделни ключове, не един блок текст: писмото ги подрежда само, а
    /// IBAN в свое поле може да се провери.
    /// </summary>
    public const string BankaIme = "Shop.Bank.Name";
    public const string BankaIban = "Shop.Bank.Iban";
    public const string BankaBic = "Shop.Bank.Bic";
    public const string BankaPoluchatel = "Shop.Bank.Holder";

    /// <summary>Часът по подразбиране — 16:00, както при повечето куриери.</summary>
    public const int ChasNaPriklyuchvanePoPodrazbirane = 16;

    /// <summary>
    /// Часът от настройката. Нечетима или безсмислена стойност връща
    /// подразбирането: час извън денонощието би направил всяка дата невярна.
    /// </summary>
    public static int ProchetiChas(string? stoynost)
    {
        return int.TryParse(stoynost, out var chas) && chas is >= 0 and <= 23
            ? chas
            : ChasNaPriklyuchvanePoPodrazbirane;
    }
}
