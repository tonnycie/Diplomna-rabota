using System.Text;

namespace Pero.Domain.Reports;

/// <summary>
/// Кои знаци влизат в PDF на справка (задача „Анализи → Приходи“, 4.5).
///
/// PDF-ът е с Arial, а библиотеката пада шумно при знак, който шрифтът няма
/// (`ThrowOnMissingTextGlyphs` остава включено — иначе буквата тихо става
/// квадратче). Емоджи в име на продукт иначе би спряло цялата справка.
/// Затова свободният текст (имена, категории, кодове) минава през СПИСЪК С
/// ПОЗВОЛЕНИ ОБХВАТИ: каквото не е в него, се маха; остане ли празно, пише
/// „—“. Excel и CSV пазят знаците — там шрифтът е на човека.
///
/// Списъкът се доказва с тест, който прави PDF с всеки позволен знак при
/// включено шумно падане: падне ли, знакът излиза от списъка.
/// </summary>
public static class PdfZnaci
{
    public const string Prazno = "—";

    /// <summary>Позволените обхвати, двата края включително.</summary>
    public static readonly (int Ot, int Do)[] Pozvoleni =
    [
        (0x0020, 0x007E), // латиница, цифри, препинателни
        (0x00A0, 0x00FF), // непрекъсваем интервал, ©, ®, °, «, », ×, латиница с ударения
        (0x0100, 0x017F), // разширена латиница: č, ł, ő, ž
        (0x0400, 0x045F), // кирилица
        (0x2013, 0x2014), // – —
        (0x2018, 0x201E), // ‘ ’ ‚ “ ” „
        (0x2020, 0x2022), // † ‡ •
        (0x2026, 0x2026), // …
        (0x2030, 0x2030), // ‰
        (0x2039, 0x203A), // ‹ ›
        (0x20AC, 0x20AC), // €
        (0x2116, 0x2116), // №
        (0x2122, 0x2122), // ™
    ];

    public static bool Pozvolen(int znak) =>
        Pozvoleni.Any(obhvat => znak >= obhvat.Ot && znak <= obhvat.Do);

    /// <summary>Всеки позволен знак, един по един — за теста на списъка.</summary>
    public static IEnumerable<int> VsichkiPozvoleni() =>
        Pozvoleni.SelectMany(obhvat => Enumerable.Range(obhvat.Ot, obhvat.Do - obhvat.Ot + 1));

    /// <summary>
    /// Текстът за PDF: непозволените знаци (по пълни знаци, не по половинки
    /// на емоджи) се махат, новите редове и табулациите стават интервали,
    /// поредните интервали — един. Празното става „—“.
    /// </summary>
    public static string Ochisti(string? tekst)
    {
        if (string.IsNullOrWhiteSpace(tekst))
        {
            return Prazno;
        }

        var izhod = new StringBuilder(tekst.Length);
        var predenInterval = false;

        foreach (var znak in tekst.EnumerateRunes())
        {
            var kod = znak.Value is '\t' or '\n' or '\r' ? ' ' : znak.Value;

            if (!Pozvolen(kod))
            {
                continue;
            }

            var interval = kod is ' ' or 0x00A0;

            if (interval && predenInterval)
            {
                continue;
            }

            izhod.Append(char.ConvertFromUtf32(kod));
            predenInterval = interval;
        }

        var chist = izhod.ToString().Trim(' ', '\u00A0');

        return chist.Length == 0 ? Prazno : chist;
    }
}
