using QuestPDF.Infrastructure;

namespace Pero.Application.Common.Pdf;

/// <summary>
/// Настройките на QuestPDF — на едно място за всички документи (задача
/// „Анализи → Приходи“, 4.5). Бяха в статичния конструктор на
/// `WaybillDocument`: справка, поискана преди първата товарителница, щеше да
/// тръгне без лиценз и без системни шрифтове и да падне.
///
/// Всеки документ вика <see cref="Configure"/> преди да генерира. Настройките
/// са глобални за библиотеката и се задават веднъж; повторното викане е
/// безплатно.
/// </summary>
public static class PdfLibrary
{
    /// <summary>
    /// Шрифт със сигурна кирилица. QuestPDF идва с Lato, чиито начертания не
    /// покриват кирилицата. Arial е на всяка Windows машина, каквато е и
    /// средата на проекта; на Linux сървър ще трябва шрифт.
    /// </summary>
    public const string Shrift = "Arial";

    private static readonly Lazy<bool> Nastroeno = new(() =>
    {
        QuestPDF.Settings.License = LicenseType.Community;

        // От 2026.9 QuestPDF не гледа системните шрифтове по подразбиране, а
        // вграденият Lato няма кирилица — затова системните се включват
        // изрично, вместо да се разпространява чужд шрифт с кода.
        QuestPDF.Settings.UseSystemFonts = true;

        // Падай ШУМНО при липсващ глиф или шрифт: иначе буквата тихо става
        // квадратче и грешката я намира читателят, не тестът.
        QuestPDF.Settings.ThrowOnMissingTextGlyphs = true;
        QuestPDF.Settings.ThrowOnMissingFontFamilies = true;

        return true;
    }, LazyThreadSafetyMode.ExecutionAndPublication);

    public static void Configure() => _ = Nastroeno.Value;
}
