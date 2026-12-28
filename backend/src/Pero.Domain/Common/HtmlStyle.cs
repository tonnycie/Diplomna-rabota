using System.Globalization;

namespace Pero.Domain.Common;

/// <summary>
/// Атрибутът `style` в описанията на продукта (Р196): подравняване, отстъп и
/// цвят на текста, нищо друго.
///
/// Не се преписва, а се ПИШЕ НАНОВО от познатите стойности, както и самите
/// етикети. Затова няма какво да се заобиколи: `url(…)`, `expression`, `var(…)`,
/// `!important` и `position` просто не са сред тях.
/// </summary>
internal static class HtmlStyle
{
    private static readonly HashSet<string> SPodravnyavane =
        ["p", "h1", "h2", "h3", "h4", "h5", "h6"];

    private static readonly HashSet<string> Podravnyavaniya = ["left", "center", "right"];

    /// <summary>Четирите нива на бутона за отстъп, по 40 px.</summary>
    private static readonly HashSet<string> Otstapi = ["40px", "80px", "120px", "160px"];

    /// <summary>Готовият атрибут, или `null`, когато не остава нищо.</summary>
    public static string? Clean(string etiket, string? stil)
    {
        if (string.IsNullOrWhiteSpace(stil))
        {
            return null;
        }

        string? podravnyavane = null;
        string? otstap = null;
        string? tsvyat = null;

        foreach (var dvoyka in stil.Split(';'))
        {
            var dveTochki = dvoyka.IndexOf(':');

            if (dveTochki < 0)
            {
                continue;
            }

            var stoynost = dvoyka[(dveTochki + 1)..].Trim().ToLowerInvariant();

            // Последната ГОДНА стойност печели, както в браузъра.
            switch (dvoyka[..dveTochki].Trim().ToLowerInvariant())
            {
                case "text-align" when Podravnyavaniya.Contains(stoynost):
                    podravnyavane = stoynost;
                    break;

                case "padding-left" when Otstapi.Contains(stoynost):
                    otstap = stoynost;
                    break;

                case "color":
                    tsvyat = Tsvyat(stoynost) ?? tsvyat;
                    break;
            }
        }

        if (etiket == "span")
        {
            return tsvyat is null ? null : $"color: {tsvyat};";
        }

        if (!SPodravnyavane.Contains(etiket))
        {
            return null;
        }

        return (podravnyavane, otstap) switch
        {
            (null, null) => null,
            (not null, null) => $"text-align: {podravnyavane};",
            (null, not null) => $"padding-left: {otstap};",
            _ => $"text-align: {podravnyavane}; padding-left: {otstap};",
        };
    }

    /// <summary>
    /// `#rgb`, `#rrggbb` и `rgb(r, g, b)` като `#rrggbb`. Всичко друго е `null`.
    /// </summary>
    private static string? Tsvyat(string stoynost)
    {
        if (stoynost.StartsWith('#'))
        {
            var znatsi = stoynost[1..];

            if (!znatsi.All(char.IsAsciiHexDigit))
            {
                return null;
            }

            return znatsi.Length switch
            {
                6 => stoynost,
                3 => "#" + string.Concat(znatsi.Select(znak => new string(znak, 2))),
                _ => null,
            };
        }

        if (!stoynost.StartsWith("rgb(", StringComparison.Ordinal) || !stoynost.EndsWith(')'))
        {
            return null;
        }

        var chasti = stoynost[4..^1].Split(',');

        if (chasti.Length != 3)
        {
            return null;
        }

        var izhod = "#";

        foreach (var chast in chasti)
        {
            // `NumberStyles.None` не пуска знак, точка и нелатински цифри, а
            // `byte` пази границата 255.
            if (!byte.TryParse(
                    chast.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var chislo))
            {
                return null;
            }

            izhod += chislo.ToString("x2", CultureInfo.InvariantCulture);
        }

        return izhod;
    }
}
