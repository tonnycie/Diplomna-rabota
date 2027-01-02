using System.Globalization;
using System.Net;
using System.Text;
using Pero.Application.Orders;
using Pero.Domain.Shipping;

namespace Pero.Application.Email;

/// <param name="BankaIme">Банковите данни — празни, когато плащането не е превод.</param>
public readonly record struct BankoviDanni(
    string BankaIme,
    string Iban,
    string Bic,
    string Poluchatel);

/// <summary>
/// Писмото за потвърждение на поръчка (решение Р140).
///
/// Отделен файл от `EmailTemplates`: онзи е за служебните писма (парола,
/// покана, потвърждение на имейл), а това е ТЪРГОВСКИ документ — с редове,
/// суми и данъчна разбивка. Двете се менят по различни поводи и от различни
/// хора.
///
/// Стиловете са вградени (`style="…"`), защото пощенските клиенти махат
/// `&lt;style&gt;` блоковете — същото правило като в `EmailTemplates`.
/// </summary>
public static class OrderEmail
{
    public const string OrderPlacedKind = "order.placed";

    // Рамката и цветовете са `internal`, а не частни, защото Етап 13 добави
    // второ търговско писмо (`OrderStatusEmail`). Второ копие на рамката значи
    // две писма, които се разминават при първата смяна на шрифта — и клиентът
    // вижда два различни магазина в един ден.
    internal const string Mastilo = "#141413";
    internal const string VtoriTekst = "#6E675C";
    internal const string Liniya = "#E2DCCF";
    internal const string Karta = "#FBF9F4";
    internal const string TamnoZlatno = "#7A5F26";

    internal const string Zaglavnishrift = "Georgia,'Times New Roman',serif";
    internal const string Tekstovishrift = "-apple-system,'Segoe UI',Roboto,Arial,sans-serif";

    private static readonly CultureInfo BgKultura = CultureInfo.GetCultureInfo("bg-BG");

    public static EmailContent Potvardena(
        OrderView porachka,
        string vrazkaKamPorachkata,
        BankoviDanni banka)
    {
        var zaglavie = $"Поръчка {porachka.Number}";

        var html = Stranica(zaglavie, $"""
            <p style="{Paragraf()}">
              Благодарим! Поръчката е приета и вече я подготвяме.
            </p>

            {KutiyaSaSrok(porachka)}

            {Redove(porachka)}

            {Sumi(porachka)}

            {Dostavka(porachka)}

            {Plashtane(porachka, banka)}

            <p style="{Paragraf()}">
              <a href="{Escape(vrazkaKamPorachkata)}"
                 style="color:{TamnoZlatno};font-weight:600;">Виж поръчката онлайн</a>
            </p>

            <p style="{Dreben()}">
              Ако нещо не е наред, отговори на това писмо или се обади на 02 123 4567.
            </p>
            """);

        return new EmailContent(OrderPlacedKind, zaglavie, html, Tekst(porachka, vrazkaKamPorachkata, banka));
    }

    // --- Части на писмото -----------------------------------------------------

    /// <summary>
    /// Срокът е ПЪРВОТО нещо след благодарността.
    ///
    /// Не номерът: номерът е за магазина, датата е за клиента. Решение 8 на
    /// checkout макета стига дотук — около една пета изоставят заради бавна
    /// доставка, а неизвестната доставка се чете като бавна.
    /// </summary>
    private static string KutiyaSaSrok(OrderView porachka) =>
        $"""
         <table role="presentation" width="100%" cellpadding="0" cellspacing="0"
                style="background:{Karta};border:1px solid {Liniya};border-radius:2px;margin:0 0 24px;">
           <tr>
             <td style="padding:16px 20px;font-family:{Tekstovishrift};">
               <p style="margin:0 0 4px;font-size:13px;color:{VtoriTekst};">Очаквай доставката</p>
               <p style="margin:0;font-size:18px;font-weight:600;color:{Mastilo};">
                 {Escape(Srok(porachka))}
               </p>
               <p style="margin:8px 0 0;font-size:13px;color:{VtoriTekst};">
                 Номер на поръчката: <strong style="color:{Mastilo};">{Escape(porachka.Number)}</strong>
               </p>
             </td>
           </tr>
         </table>
         """;

    private static string Redove(OrderView porachka)
    {
        var redove = new StringBuilder();

        foreach (var red in porachka.Items)
        {
            var podred = new List<string>();

            if (!string.IsNullOrWhiteSpace(red.VariantLabel))
            {
                podred.Add(Escape(red.VariantLabel));
            }

            if (!string.IsNullOrWhiteSpace(red.Sku))
            {
                podred.Add(Escape(red.Sku));
            }

            // Гравирането се ИЗПИСВА в писмото: то е единственото нещо в
            // поръчката, което не може да се поправи след изработката, и
            // клиентът трябва да го види, докато още има време да се обади.
            if (!string.IsNullOrWhiteSpace(red.EngravingText))
            {
                podred.Add($"гравиране: „{Escape(red.EngravingText)}“");
            }

            redove.Append($"""
                <tr>
                  <td style="padding:10px 0;border-bottom:1px solid {Liniya};font-family:{Tekstovishrift};">
                    <p style="margin:0;font-size:15px;color:{Mastilo};">
                      {Escape(red.ProductName)}
                    </p>
                    <p style="margin:3px 0 0;font-size:13px;color:{VtoriTekst};">
                      {string.Join(" · ", podred)}
                    </p>
                  </td>
                  <td align="right" style="padding:10px 0;border-bottom:1px solid {Liniya};
                             font-family:{Tekstovishrift};white-space:nowrap;vertical-align:top;">
                    <p style="margin:0;font-size:13px;color:{VtoriTekst};">{red.Quantity} бр.</p>
                    <p style="margin:3px 0 0;font-size:15px;font-weight:600;color:{Mastilo};">
                      {Pari(red.LineTotal)}
                    </p>
                  </td>
                </tr>
                """);
        }

        return $"""
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin:0 0 20px;">
              {redove}
            </table>
            """;
    }

    private static string Sumi(OrderView porachka)
    {
        var redove = new StringBuilder();

        redove.Append(Red("Междинна сума", Pari(porachka.Subtotal)));

        if (porachka.Discount > 0m)
        {
            var etiket = string.IsNullOrWhiteSpace(porachka.CouponCode)
                ? "Отстъпка"
                : $"Отстъпка ({Escape(porachka.CouponCode)})";

            redove.Append(Red(etiket, "−" + Pari(porachka.Discount)));
        }

        redove.Append(Red(
            "Доставка",
            porachka.ShippingCost <= 0m ? "Безплатна" : Pari(porachka.ShippingCost)));

        return $"""
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin:0 0 20px;">
              {redove}
              <tr>
                <td style="padding:12px 0 0;border-top:2px solid {Mastilo};font-family:{Tekstovishrift};">
                  <p style="margin:0;font-size:16px;font-weight:600;color:{Mastilo};">Общо</p>
                </td>
                <td align="right" style="padding:12px 0 0;border-top:2px solid {Mastilo};font-family:{Tekstovishrift};">
                  <p style="margin:0;font-size:20px;font-weight:600;color:{Mastilo};">{Pari(porachka.Total)}</p>
                  <p style="margin:2px 0 0;font-size:12px;color:{VtoriTekst};">{Leva(porachka.TotalLeva)}</p>
                </td>
              </tr>
              <tr>
                <td colspan="2" style="padding:6px 0 0;font-family:{Tekstovishrift};">
                  <p style="margin:0;font-size:12px;color:{VtoriTekst};text-align:right;">
                    {RedZaDds(porachka)}
                  </p>
                </td>
              </tr>
            </table>
            """;
    }

    /// <summary>
    /// Редът под „Общо“. Без регистрация по ДДС (ставка 0, Р321) „с включено ДДС“
    /// би било невярно, а основата и данъкът — нула: казва се, че не е начислен.
    /// </summary>
    private static string RedZaDds(OrderView porachka) =>
        porachka.VatRate > 0m
            ? $"с включено ДДС {Procent(porachka.VatRate)} · основа {Pari(porachka.NetAmount)} · данък {Pari(porachka.TaxAmount)}"
            : "ДДС не е начислен.";

    /// <summary>
    /// Къде отива пратката: името на офиса или адресът.
    ///
    /// Един метод за двете версии на писмото, защото пропускът му в едната е
    /// точно толкова скъп: човек, избрал грешен офис, го хваща само ако го
    /// види написан.
    /// </summary>
    private static string Kade(OrderView porachka) =>
        string.IsNullOrWhiteSpace(porachka.OfficeLabel)
            ? string.Join(", ", new[] { porachka.City, porachka.Street, porachka.PostalCode }
                .Where(chast => !string.IsNullOrWhiteSpace(chast)))
            : porachka.OfficeLabel;

    private static string Dostavka(OrderView porachka)
    {
        var adres = Kade(porachka);

        var belezhka = string.IsNullOrWhiteSpace(porachka.Note)
            ? string.Empty
            : $"""<p style="{Dreben()}">Бележка: {Escape(porachka.Note)}</p>""";

        return $"""
            <h2 style="margin:24px 0 10px;font-family:{Zaglavnishrift};font-size:17px;
                       font-weight:500;color:{Mastilo};">Доставка</h2>
            <p style="{Paragraf()}">
              {Escape(porachka.ShippingName)}<br>
              {Escape(porachka.CustomerName)}<br>
              {Escape(adres ?? string.Empty)}<br>
              {Escape(porachka.Phone)}
            </p>
            {belezhka}
            """;
    }

    /// <summary>
    /// Плащането — и ТУК са банковите данни при превод (Р118, Р140).
    ///
    /// Поръчката се приема веднага, но тръгва след постъпване на сумата. Това
    /// е казано на екрана преди натискането и се повтаря тук, защото писмото е
    /// мястото, където клиентът ще търси сметката.
    /// </summary>
    private static string Plashtane(OrderView porachka, BankoviDanni banka)
    {
        var dopalnitelno = porachka.PaymentCode switch
        {
            PaymentCodes.BankovPrevod when !string.IsNullOrWhiteSpace(banka.Iban) =>
                $"""
                 <table role="presentation" width="100%" cellpadding="0" cellspacing="0"
                        style="background:{Karta};border:1px solid {Liniya};margin:10px 0 0;">
                   <tr>
                     <td style="padding:14px 18px;font-family:{Tekstovishrift};font-size:14px;color:{Mastilo};">
                       <p style="margin:0 0 6px;">
                         <strong>IBAN:</strong> {Escape(banka.Iban)}
                       </p>
                       <p style="margin:0 0 6px;"><strong>BIC:</strong> {Escape(banka.Bic)}</p>
                       <p style="margin:0 0 6px;"><strong>Получател:</strong> {Escape(banka.Poluchatel)}</p>
                       <p style="margin:0 0 6px;"><strong>Банка:</strong> {Escape(banka.BankaIme)}</p>
                       <p style="margin:0;">
                         <strong>Основание:</strong> {Escape(porachka.Number)}
                       </p>
                     </td>
                   </tr>
                 </table>
                 <p style="{Dreben()}">
                   Поръчката тръгва след постъпване на сумата.
                 </p>
                 """,

            // При наложен платеж сумата е ЗАДАЧА, не разписка (решение 19 на
            // макета за потвърждението): „Приготви“, не „Платено“.
            PaymentCodes.NalozhenPlatezh =>
                $"""
                 <p style="{Dreben()}">
                   Приготви {Pari(porachka.Total)} за куриера. Няма допълнителна такса.
                 </p>
                 """,

            _ => string.Empty,
        };

        return $"""
            <h2 style="margin:24px 0 10px;font-family:{Zaglavnishrift};font-size:17px;
                       font-weight:500;color:{Mastilo};">Плащане</h2>
            <p style="{Paragraf()}">{Escape(porachka.PaymentName)}</p>
            {dopalnitelno}
            """;
    }

    // --- Текстовата версия ------------------------------------------------------

    /// <summary>
    /// Същото писмо без HTML.
    ///
    /// Не е формалност: пощенски клиент с изключени изображения и стилове
    /// показва точно нея, а и тя е онова, което се чете на глас от екранен
    /// четец без поддръжка на HTML поща.
    /// </summary>
    private static string Tekst(OrderView porachka, string vrazka, BankoviDanni banka)
    {
        var redove = new StringBuilder();

        foreach (var red in porachka.Items)
        {
            redove.AppendLine($"  {red.Quantity} × {red.ProductName} — {Pari(red.LineTotal)}");

            if (!string.IsNullOrWhiteSpace(red.EngravingText))
            {
                redove.AppendLine($"     гравиране: „{red.EngravingText}“");
            }
        }

        var otstapka = porachka.Discount > 0m
            ? $"Отстъпка: −{Pari(porachka.Discount)}\n"
            : string.Empty;

        var bankaTekst = porachka.PaymentCode == PaymentCodes.BankovPrevod
            && !string.IsNullOrWhiteSpace(banka.Iban)
                ? $"""

                   Данни за превод:
                     IBAN: {banka.Iban}
                     BIC: {banka.Bic}
                     Получател: {banka.Poluchatel}
                     Основание: {porachka.Number}

                   Поръчката тръгва след постъпване на сумата.
                   """
                : string.Empty;

        return $"""
            Поръчка {porachka.Number}

            Благодарим! Поръчката е приета и вече я подготвяме.

            Очаквай доставката {Srok(porachka)}.

            {redove}
            Междинна сума: {Pari(porachka.Subtotal)}
            {otstapka}Доставка: {(porachka.ShippingCost <= 0m ? "Безплатна" : Pari(porachka.ShippingCost))}
            Общо: {Pari(porachka.Total)} ({Leva(porachka.TotalLeva)}), {(porachka.VatRate > 0m ? "с включено ДДС" : "ДДС не е начислен.")}

            Доставка: {porachka.ShippingName}
            {porachka.CustomerName}, {porachka.Phone}
            {Kade(porachka)}

            Плащане: {porachka.PaymentName}{bankaTekst}

            Виж поръчката: {vrazka}
            """;
    }

    // --- Помощници ----------------------------------------------------------------

    /// <summary>
    /// „в сряда, 4 ноември“ при точен срок, „4–5 ноември“ при диапазон.
    ///
    /// Същият формат като на витрината (Етап 11): клиентът вижда едно и също
    /// изречение на екрана и в писмото, иначе двете изглеждат като различни
    /// обещания.
    /// </summary>
    private static string Srok(OrderView porachka)
    {
        if (porachka.DeliveryFrom == porachka.DeliveryTo)
        {
            var den = porachka.DeliveryFrom.ToDateTime(TimeOnly.MinValue);

            return $"{Predlog(den)} {den.ToString("dddd, d MMMM", BgKultura)}";
        }

        var ot = porachka.DeliveryFrom.ToDateTime(TimeOnly.MinValue);
        var do_ = porachka.DeliveryTo.ToDateTime(TimeOnly.MinValue);

        return ot.Month == do_.Month
            ? $"{ot.Day}–{do_.Day} {ot.ToString("MMMM", BgKultura)}"
            : $"{ot.ToString("d MMMM", BgKultura)} – {do_.ToString("d MMMM", BgKultura)}";
    }

    /// <summary>
    /// „в“ или „във“ — предлогът получава гласна пред „в“ и „ф“.
    ///
    /// Същото правило като на витрината: „във вторник“, не „в вторник“.
    /// </summary>
    private static string Predlog(DateTime den)
    {
        var ime = den.ToString("dddd", BgKultura);

        return ime.StartsWith('в') || ime.StartsWith('ф') ? "във" : "в";
    }

    private static string Red(string etiket, string stoynost) =>
        $"""
         <tr>
           <td style="padding:5px 0;font-family:{Tekstovishrift};">
             <p style="margin:0;font-size:14px;color:{VtoriTekst};">{Escape(etiket)}</p>
           </td>
           <td align="right" style="padding:5px 0;font-family:{Tekstovishrift};">
             <p style="margin:0;font-size:14px;color:{Mastilo};">{Escape(stoynost)}</p>
           </td>
         </tr>
         """;

    internal static string Paragraf() =>
        $"margin:0 0 16px;font-size:16px;line-height:1.6;color:{Mastilo};";

    internal static string Dreben() =>
        $"margin:0 0 12px;font-size:14px;line-height:1.6;color:{VtoriTekst};";

    internal static string Pari(decimal suma) =>
        suma.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',') + " €";

    private static string Leva(decimal suma) =>
        suma.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',') + " лв.";

    private static string Procent(decimal stavka) =>
        Math.Round(stavka * 100m, 0).ToString("0", CultureInfo.InvariantCulture) + "%";

    internal static string Escape(string stoynost) => WebUtility.HtmlEncode(stoynost);

    internal static string Stranica(string zaglavie, string sadarzhanie) =>
        $"""
         <!DOCTYPE html>
         <html lang="bg">
         <head>
           <meta charset="utf-8">
           <meta name="viewport" content="width=device-width, initial-scale=1">
           <title>{Escape(zaglavie)}</title>
         </head>
         <body style="margin:0;padding:0;background:{Karta};">
           <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:{Karta};">
             <tr>
               <td align="center" style="padding:32px 16px;">
                 <table role="presentation" width="100%" cellpadding="0" cellspacing="0"
                        style="max-width:560px;background:#FFFFFF;border:1px solid {Liniya};border-radius:2px;">
                   <tr>
                     <td style="padding:32px 32px 8px;font-family:{Zaglavnishrift};">
                       <p style="margin:0 0 24px;font-size:20px;letter-spacing:0.08em;
                                 text-transform:uppercase;color:{TamnoZlatno};">Перо</p>
                       <h1 style="margin:0 0 20px;font-size:26px;line-height:1.3;
                                  font-weight:500;color:{Mastilo};">{Escape(zaglavie)}</h1>
                     </td>
                   </tr>
                   <tr>
                     <td style="padding:0 32px 32px;font-family:{Tekstovishrift};">
                       {sadarzhanie}
                     </td>
                   </tr>
                   <tr>
                     <td style="padding:20px 32px;border-top:1px solid {Liniya};font-family:{Tekstovishrift};">
                       <p style="margin:0;font-size:13px;line-height:1.6;color:{VtoriTekst};">
                         14 дни право на връщане · 2 години гаранция · 02 123 4567
                       </p>
                     </td>
                   </tr>
                 </table>
               </td>
             </tr>
           </table>
         </body>
         </html>
         """;
}
