namespace Pero.Domain.Catalog;

public enum GtinCheck
{
    Ok,

    /// <summary>Не са 8, 12, 13 или 14 цифри.</summary>
    Length,

    /// <summary>Дължината е вярна, но последната цифра не излиза от останалите.</summary>
    CheckDigit,
}

/// <summary>
/// Баркодът: EAN-8, UPC-A, EAN-13 (и ISBN с 13 цифри) или GTIN-14 (Р210).
///
/// Последната му цифра е сметната от останалите, затова сгрешен при преписване
/// номер почти винаги се познава. Това е единствената проверка, която може да
/// се направи без чужд регистър, и точно тя пази от чужд баркод в Google.
/// </summary>
public static class Gtin
{
    public const int MaxLength = 14;

    /// <summary>
    /// Без интервалите и тиретата, с които се пише върху опаковките и книгите.
    /// `null`, когато не остава нищо: празното поле не е баркод.
    /// </summary>
    public static string? Izchisti(string? napisano)
    {
        var cifri = string.Concat((napisano ?? string.Empty)
            .Where(znak => !char.IsWhiteSpace(znak) && !Tire(znak)));

        return cifri.Length == 0 ? null : cifri;
    }

    /// <summary>Подава се вече изчистен номер.</summary>
    public static GtinCheck Proveri(string gtin)
    {
        // `IsAsciiDigit`, не `IsDigit`: второто приема и арабските цифри.
        if (gtin.Length is not (8 or 12 or 13 or 14) || !gtin.All(char.IsAsciiDigit))
        {
            return GtinCheck.Length;
        }

        var sbor = 0;

        // Теглата са 3 и 1, броени отдясно, без самата контролна цифра. Така
        // едно правило стига за всички дължини.
        for (var otdyasno = 1; otdyasno < gtin.Length; otdyasno++)
        {
            var cifra = gtin[gtin.Length - 1 - otdyasno] - '0';

            sbor += otdyasno % 2 == 1 ? cifra * 3 : cifra;
        }

        var kontrolna = (10 - (sbor % 10)) % 10;

        return gtin[^1] - '0' == kontrolna ? GtinCheck.Ok : GtinCheck.CheckDigit;
    }

    private static bool Tire(char znak) => znak is '-' or '‐' or '‑' or '–' or '—';
}
