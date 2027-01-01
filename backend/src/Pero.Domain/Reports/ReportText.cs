using System.Globalization;
using System.Text;

namespace Pero.Domain.Reports;

/// <summary>
/// Текстовете на справките така, както ги пише панелът (задача „Анализи →
/// Приходи“, 4.2): парите „2682,10 €“, числата, обхватите „21–27 дек. 2026“ и
/// правилното единствено число. На екрана, в Excel и в PDF пише едно и също,
/// затова това е огледало на `periodVTekst.ts` и `@shared/pari`.
///
/// Групирането на хилядите е като на `Intl.NumberFormat('bg-BG')`: четирицифрено
/// число е без разделител („2682“), а от пет цифри нагоре разделителят е
/// непрекъсваем интервал („12 682“).
/// </summary>
public static class ReportText
{
    private const char Nerazdelim = '\u00A0';

    private static readonly string[] KratkiMeseci =
    [
        "ян.", "февр.", "март", "апр.", "май", "юни", "юли", "авг.", "септ.", "окт.", "ноем.", "дек.",
    ];

    private static readonly string[] PalniMeseci =
    [
        "януари", "февруари", "март", "април", "май", "юни",
        "юли", "август", "септември", "октомври", "ноември", "декември",
    ];

    /// <summary>„2682,10 €“, „12 682,10 €“.</summary>
    public static string Pari(decimal suma)
    {
        var tekst = Math.Abs(suma).ToString("0.00", CultureInfo.InvariantCulture);
        var tochka = tekst.IndexOf('.', StringComparison.Ordinal);

        return $"{(suma < 0 ? "-" : string.Empty)}{Grupirai(tekst[..tochka])},{tekst[(tochka + 1)..]} €";
    }

    /// <summary>„1234“, „12 345“.</summary>
    public static string Chislo(long chislo) =>
        (chislo < 0 ? "-" : string.Empty) + Grupirai(Math.Abs(chislo).ToString(CultureInfo.InvariantCulture));

    /// <summary>„30.12.2026“.</summary>
    public static string Den(DateOnly den) =>
        den.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    /// <summary>
    /// „1–30 дек. 2026“; в различни месеци на една година „1 окт. – 30 дек.
    /// 2026“; в различни години — и двата края изцяло. Като `obhvatVTekst`.
    /// </summary>
    public static string Obhvat(DateOnly ot, DateOnly doKoga)
    {
        if (ot == doKoga)
        {
            return $"{ot.Day} {KratkiMeseci[ot.Month - 1]} {ot.Year}";
        }

        if (ot.Year != doKoga.Year)
        {
            return $"{ot.Day} {KratkiMeseci[ot.Month - 1]} {ot.Year} – {doKoga.Day} {KratkiMeseci[doKoga.Month - 1]} {doKoga.Year}";
        }

        if (ot.Month != doKoga.Month)
        {
            return $"{ot.Day} {KratkiMeseci[ot.Month - 1]} – {doKoga.Day} {KratkiMeseci[doKoga.Month - 1]} {doKoga.Year}";
        }

        return $"{ot.Day}–{doKoga.Day} {KratkiMeseci[ot.Month - 1]} {ot.Year}";
    }

    /// <summary>
    /// Първата колона на „Приходи“ за седмица, месец и час (денят е дата):
    /// седмица „21–27 дек. 2026“; цял месец „декември 2026“, непълен — обхватът
    /// му; час „14:00–15:00“.
    /// </summary>
    public static string Kofa(string grupirane, DateOnly nachalo, DateOnly kray, int? chas)
    {
        if (grupirane == ReportGroups.Chas)
        {
            var ot = chas ?? 0;

            return $"{ot:D2}:00–{ot + 1:D2}:00";
        }

        if (grupirane == ReportGrouping.Mesec
            && nachalo.Day == 1
            && kray == nachalo.AddMonths(1).AddDays(-1))
        {
            return $"{PalniMeseci[nachalo.Month - 1]} {nachalo.Year}";
        }

        if (grupirane == ReportGrouping.Den)
        {
            return Den(nachalo);
        }

        return Obhvat(nachalo, kray);
    }

    /// <summary>Заглавието на първата колона на „Приходи“ според групирането.</summary>
    public static string ZaglavieNaKofata(string grupirane) => grupirane switch
    {
        ReportGroups.Chas => "Час",
        ReportGrouping.Sedmica => "Седмица",
        ReportGrouping.Mesec => "Месец",
        _ => "Дата",
    };

    /// <summary>Видът на реда с една дума: „час“, „ден“, „седмица“, „месец“ — за отказа на файла.</summary>
    public static string VidRed(string grupirane) => grupirane switch
    {
        ReportGroups.Chas => "час",
        ReportGrouping.Sedmica => "седмица",
        ReportGrouping.Mesec => "месец",
        _ => "ден",
    };

    /// <summary>„1 ден“, „30 дни“ — броят и думата с правилното единствено число.</summary>
    public static string Broy(long broy, string edno, string mnogo) =>
        $"{Chislo(broy)} {(broy == 1 ? edno : mnogo)}";

    /// <summary>Броят кофи с думата за групирането: „30 дни“, „5 седмици“, „1 месец“, „24 часа“.</summary>
    public static string BroyKofi(string grupirane, int broy) => grupirane switch
    {
        ReportGroups.Chas => Broy(broy, "час", "часа"),
        ReportGrouping.Sedmica => Broy(broy, "седмица", "седмици"),
        ReportGrouping.Mesec => Broy(broy, "месец", "месеца"),
        _ => Broy(broy, "ден", "дни"),
    };

    private static string Grupirai(string cifri)
    {
        if (cifri.Length < 5)
        {
            return cifri;
        }

        var izhod = new StringBuilder(cifri.Length + (cifri.Length / 3));
        var parvi = cifri.Length % 3;

        if (parvi > 0)
        {
            izhod.Append(cifri, 0, parvi);
        }

        for (var i = parvi; i < cifri.Length; i += 3)
        {
            if (izhod.Length > 0)
            {
                izhod.Append(Nerazdelim);
            }

            izhod.Append(cifri, i, 3);
        }

        return izhod.ToString();
    }
}
