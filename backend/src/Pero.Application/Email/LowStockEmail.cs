using System.Text;
using Pero.Application.Stock;

namespace Pero.Application.Email;

/// <summary>
/// Напомнянето за ниска наличност (Етап 13, Ф2.2).
///
/// **Едно писмо със списък, не писмо на вариант.** Магазин с двайсет
/// привършващи варианта би получил двайсет писма в една сутрин — и щеше да
/// започне да ги трие, без да ги чете. Списъкът е сортиран по спешност, за да
/// може човек, който има време за три реда, да прочете правилните три.
///
/// Изчерпаните са най-горе и се броят отделно в заглавието: „изчерпан“ е
/// продажба, която вече не се случва, а „на привършване“ е такава, която може
/// да се спаси.
/// </summary>
public static class LowStockEmail
{
    public const string Kind = "stock.low";

    public static EmailContent Sglobi(IReadOnlyList<LowStockRow> redove, string vrazkaKamSklada)
    {
        var izcherpani = redove.Count(red => red.Nalichnost <= 0);

        var zaglavie = izcherpani > 0
            ? $"Склад: {izcherpani} {Broyka(izcherpani, "изчерпан", "изчерпани")}, "
                + $"{redove.Count} общо под прага"
            : $"Склад: {redove.Count} {Broyka(redove.Count, "вариант", "варианта")} на привършване";

        var html = OrderEmail.Stranica(zaglavie, $"""
            <p style="{OrderEmail.Paragraf()}">
              Това са вариантите, чиято наличност е паднала до прага им или под
              него. Списъкът е подреден по спешност.
            </p>

            {Tablica(redove)}

            <p style="{OrderEmail.Paragraf()}">
              <a href="{OrderEmail.Escape(vrazkaKamSklada)}"
                 style="color:{OrderEmail.TamnoZlatno};font-weight:600;">Отвори склада</a>
            </p>

            <p style="{OrderEmail.Dreben()}">
              Вариант без зададен праг не се следи и не влиза в това писмо.
            </p>
            """);

        var tekst = new StringBuilder();

        tekst.AppendLine(zaglavie).AppendLine();

        foreach (var red in redove)
        {
            tekst.AppendLine($"{Imeto(red)} — {red.Nalichnost} бр. (праг {red.Prag})");
        }

        tekst.AppendLine().AppendLine(vrazkaKamSklada);

        return new EmailContent(Kind, zaglavie, html, tekst.ToString());
    }

    private static string Tablica(IReadOnlyList<LowStockRow> redove)
    {
        var tyalo = new StringBuilder();

        foreach (var red in redove)
        {
            // Изчерпаното се КАЗВА с дума, не само с нула: нулата в колона с
            // числа се изпуска с очи, а думата спира погледа.
            var sastoyanie = red.Nalichnost <= 0
                ? $"<strong style=\"color:#A23B32;\">изчерпан</strong>"
                : $"{red.Nalichnost} бр. при праг {red.Prag}";

            tyalo.Append($"""
                <tr>
                  <td style="padding:7px 0;border-bottom:1px solid {OrderEmail.Liniya};
                             font-family:{OrderEmail.Tekstovishrift};font-size:14px;">
                    {OrderEmail.Escape(Imeto(red))}
                    {(red.Sku is null ? string.Empty
                        : $"<div style=\"font-size:12.5px;color:{OrderEmail.VtoriTekst};\">"
                          + $"№ {OrderEmail.Escape(red.Sku)}</div>")}
                  </td>
                  <td align="right" style="padding:7px 0;border-bottom:1px solid {OrderEmail.Liniya};
                             font-family:{OrderEmail.Tekstovishrift};font-size:14px;
                             color:{OrderEmail.Mastilo};white-space:nowrap;">
                    {sastoyanie}
                  </td>
                </tr>
                """);
        }

        return $"""
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0"
                   style="margin:0 0 20px;">
              {tyalo}
            </table>
            """;
    }

    private static string Imeto(LowStockRow red) =>
        red.VariantLabel is null ? red.ProductName : $"{red.ProductName} · {red.VariantLabel}";

    private static string Broyka(int broy, string edno, string mnogo) =>
        broy == 1 ? edno : mnogo;
}
