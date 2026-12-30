using System.Text;
using Pero.Domain.Orders;

namespace Pero.Application.Email;

/// <param name="Nomer">Номерът на поръчката — първото, което клиентът търси.</param>
/// <param name="Ime">Името на купувача, за обръщението.</param>
/// <param name="Vrazka">Връзката към поръчката онлайн (с токена при гост).</param>
/// <param name="TovaritelnicaNomer">Номерът на товарителницата при изпращане.</param>
/// <param name="TovaritelnicaVrazka">Сглобената връзка за проследяване или `null`.</param>
/// <param name="Prichina">Причината за отказ, с думите на търговеца.</param>
public readonly record struct SastoyanieFakti(
    string Nomer,
    string Ime,
    string Vrazka,
    string? TovaritelnicaNomer,
    string? TovaritelnicaVrazka,
    string? Prichina);

/// <summary>
/// Писмата при смяна на състоянието (Етап 13; Р233 отмени Р152).
///
/// Пет писма, не едно с променлив текст: „приехме я“, „тръгна“, „доставена
/// е“, „отказахме я“ и „отбелязано е връщане“ са различни новини и клиентът
/// ги чете в различно настроение. Едно писмо с подменено изречение рано или
/// късно казва „Благодарим за поръчката!“ над съобщение за отказ.
///
/// Рамката и цветовете идват от `OrderEmail`, за да няма два магазина в една
/// пощенска кутия.
/// </summary>
public static class OrderStatusEmail
{
    public const string AcceptedKind = "order.accepted";

    public const string ShippedKind = "order.shipped";

    public const string DeliveredKind = "order.delivered";

    public const string CancelledKind = "order.cancelled";

    public const string ReturnedKind = "order.returned";

    /// <summary>
    /// Писмото за това състояние, или `null`, когато състоянието мълчи.
    ///
    /// Решението „праща ли се писмо“ живее в `OrderWorkflow.PrashtaLiPismo`;
    /// тук е само съдържанието. Но проверката се повтаря и тук нарочно: услуга,
    /// която извика този метод без да пита правилото, трябва да получи `null`,
    /// а не измислено писмо.
    /// </summary>
    public static EmailContent? Za(string sastoyanie, SastoyanieFakti fakti) => sastoyanie switch
    {
        OrderStatus.Prieta => Prieta(fakti),
        OrderStatus.Izpratena => Izpratena(fakti),
        OrderStatus.Dostavena => Dostavena(fakti),
        OrderStatus.Otkazana => Otkazana(fakti),
        OrderStatus.Vrasteno => Vrasteno(fakti),
        _ => null,
    };

    // --- Приета ---------------------------------------------------------------

    private static EmailContent Prieta(SastoyanieFakti fakti)
    {
        var zaglavie = $"Поръчка {fakti.Nomer} е приета";

        var html = OrderEmail.Stranica(zaglavie, $"""
            <p style="{OrderEmail.Paragraf()}">
              Здравей, {OrderEmail.Escape(fakti.Ime)}!
            </p>

            <p style="{OrderEmail.Paragraf()}">
              Приехме поръчка {OrderEmail.Escape(fakti.Nomer)} и вече подготвяме
              пратката. Ще получиш второ писмо в деня, в който тръгне — с номер
              на товарителницата.
            </p>

            {Butonat(fakti.Vrazka, "Виж поръчката")}

            <p style="{OrderEmail.Dreben()}">
              Ако нещо трябва да се промени, отговори на това писмо или се обади
              на 02 123 4567. Докато пратката не е предадена на куриера, още
              можем.
            </p>
            """);

        var tekst = new StringBuilder()
            .AppendLine($"Здравей, {fakti.Ime}!")
            .AppendLine()
            .AppendLine($"Приехме поръчка {fakti.Nomer} и вече подготвяме пратката.")
            .AppendLine("Ще получиш второ писмо в деня, в който тръгне.")
            .AppendLine()
            .AppendLine(fakti.Vrazka)
            .AppendLine()
            .AppendLine("Ако нещо трябва да се промени: 02 123 4567.")
            .ToString();

        return new EmailContent(AcceptedKind, zaglavie, html, tekst);
    }

    // --- Изпратена ------------------------------------------------------------

    private static EmailContent Izpratena(SastoyanieFakti fakti)
    {
        var zaglavie = $"Поръчка {fakti.Nomer} тръгна";

        var html = OrderEmail.Stranica(zaglavie, $"""
            <p style="{OrderEmail.Paragraf()}">
              Здравей, {OrderEmail.Escape(fakti.Ime)}!
            </p>

            <p style="{OrderEmail.Paragraf()}">
              Предадохме поръчка {OrderEmail.Escape(fakti.Nomer)} на куриера.
            </p>

            {Tovaritelnica(fakti)}

            {Butonat(fakti.Vrazka, "Виж поръчката")}

            <p style="{OrderEmail.Dreben()}">
              Куриерът ще се обади на телефона от поръчката. Имаш 14 дни право на
              връщане от деня на получаването.
            </p>
            """);

        var tekst = new StringBuilder()
            .AppendLine($"Здравей, {fakti.Ime}!")
            .AppendLine()
            .AppendLine($"Предадохме поръчка {fakti.Nomer} на куриера.")
            .AppendLine();

        if (!string.IsNullOrWhiteSpace(fakti.TovaritelnicaNomer))
        {
            tekst.AppendLine($"Товарителница: {fakti.TovaritelnicaNomer}");

            if (!string.IsNullOrWhiteSpace(fakti.TovaritelnicaVrazka))
            {
                tekst.AppendLine($"Проследяване: {fakti.TovaritelnicaVrazka}");
            }

            tekst.AppendLine();
        }

        tekst
            .AppendLine(fakti.Vrazka)
            .AppendLine()
            .AppendLine("Имаш 14 дни право на връщане от деня на получаването.");

        return new EmailContent(ShippedKind, zaglavie, html, tekst.ToString());
    }

    /// <summary>
    /// Номерът е ПЪРВОТО нещо в кутията, връзката — второто.
    ///
    /// Номерът се показва дори без връзка: магазин без договор с куриера пак
    /// дава на клиента какво да каже по телефона (Р154).
    /// </summary>
    private static string Tovaritelnica(SastoyanieFakti fakti)
    {
        if (string.IsNullOrWhiteSpace(fakti.TovaritelnicaNomer))
        {
            return string.Empty;
        }

        var vrazka = string.IsNullOrWhiteSpace(fakti.TovaritelnicaVrazka)
            ? string.Empty
            : $"""
               <p style="margin:8px 0 0;font-size:14px;">
                 <a href="{OrderEmail.Escape(fakti.TovaritelnicaVrazka)}"
                    style="color:{OrderEmail.TamnoZlatno};font-weight:600;">Проследи пратката</a>
               </p>
               """;

        return $"""
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0"
                   style="margin:0 0 20px;background:{OrderEmail.Karta};
                          border:1px solid {OrderEmail.Liniya};border-radius:2px;">
              <tr>
                <td style="padding:16px 20px;font-family:{OrderEmail.Tekstovishrift};">
                  <p style="margin:0;font-size:13px;letter-spacing:0.04em;
                            text-transform:uppercase;color:{OrderEmail.VtoriTekst};">Товарителница</p>
                  <p style="margin:4px 0 0;font-size:18px;color:{OrderEmail.Mastilo};">
                    {OrderEmail.Escape(fakti.TovaritelnicaNomer)}
                  </p>
                  {vrazka}
                </td>
              </tr>
            </table>
            """;
    }

    // --- Доставена (Р233) -------------------------------------------------------

    /// <summary>
    /// Кратко е нарочно: новината клиентът я знае — държи кутията в ръце.
    /// Писмото е закачалката за 14-те дни право на връщане.
    /// </summary>
    private static EmailContent Dostavena(SastoyanieFakti fakti)
    {
        var zaglavie = $"Поръчка {fakti.Nomer} е доставена";

        var html = OrderEmail.Stranica(zaglavie, $"""
            <p style="{OrderEmail.Paragraf()}">
              Здравей, {OrderEmail.Escape(fakti.Ime)}!
            </p>

            <p style="{OrderEmail.Paragraf()}">
              Поръчка {OrderEmail.Escape(fakti.Nomer)} е отбелязана като
              доставена. Благодарим, че избра „Перо“!
            </p>

            {Butonat(fakti.Vrazka, "Виж поръчката")}

            <p style="{OrderEmail.Dreben()}">
              Имаш 14 дни право на връщане от деня на получаването. Ако нещо не
              е наред, отговори на това писмо или се обади на 02 123 4567.
            </p>
            """);

        var tekst = new StringBuilder()
            .AppendLine($"Здравей, {fakti.Ime}!")
            .AppendLine()
            .AppendLine($"Поръчка {fakti.Nomer} е отбелязана като доставена.")
            .AppendLine()
            .AppendLine(fakti.Vrazka)
            .AppendLine()
            .AppendLine("Имаш 14 дни право на връщане от деня на получаването.")
            .ToString();

        return new EmailContent(DeliveredKind, zaglavie, html, tekst);
    }

    // --- Отказана -------------------------------------------------------------

    private static EmailContent Otkazana(SastoyanieFakti fakti)
    {
        var zaglavie = $"Поръчка {fakti.Nomer} е отказана";

        // Причината влиза в писмото, когато я има. Писмо „отказахме поръчката
        // ти“ без причина оставя клиента да гадае — и да се обади, за да пита.
        var prichina = string.IsNullOrWhiteSpace(fakti.Prichina)
            ? string.Empty
            : $"""
               <p style="{OrderEmail.Paragraf()}">
                 Причина: {OrderEmail.Escape(fakti.Prichina)}
               </p>
               """;

        var html = OrderEmail.Stranica(zaglavie, $"""
            <p style="{OrderEmail.Paragraf()}">
              Здравей, {OrderEmail.Escape(fakti.Ime)}!
            </p>

            <p style="{OrderEmail.Paragraf()}">
              Поръчка {OrderEmail.Escape(fakti.Nomer)} е отказана и нищо няма да
              бъде изпратено.
            </p>

            {prichina}

            <p style="{OrderEmail.Dreben()}">
              Ако вече си платил, парите се връщат по същия път, по който са
              дошли. Обади се на 02 123 4567, ако нещо не е както го очакваш.
            </p>

            {Butonat(fakti.Vrazka, "Виж поръчката")}
            """);

        var tekst = new StringBuilder()
            .AppendLine($"Здравей, {fakti.Ime}!")
            .AppendLine()
            .AppendLine($"Поръчка {fakti.Nomer} е отказана и нищо няма да бъде изпратено.")
            .AppendLine();

        if (!string.IsNullOrWhiteSpace(fakti.Prichina))
        {
            tekst.AppendLine($"Причина: {fakti.Prichina}").AppendLine();
        }

        tekst
            .AppendLine("Ако вече си платил, парите се връщат по същия път.")
            .AppendLine()
            .AppendLine(fakti.Vrazka);

        return new EmailContent(CancelledKind, zaglavie, html, tekst.ToString());
    }

    // --- Върната (Р233) -----------------------------------------------------------

    /// <summary>
    /// Потвърждение, не новина: клиентът сам е върнал пратката. Писмото е
    /// разписката, че магазинът го е отбелязал — и причината, ако я има.
    /// </summary>
    private static EmailContent Vrasteno(SastoyanieFakti fakti)
    {
        var zaglavie = $"По поръчка {fakti.Nomer} е отбелязано връщане";

        var prichina = string.IsNullOrWhiteSpace(fakti.Prichina)
            ? string.Empty
            : $"""
               <p style="{OrderEmail.Paragraf()}">
                 Причина: {OrderEmail.Escape(fakti.Prichina)}
               </p>
               """;

        var html = OrderEmail.Stranica(zaglavie, $"""
            <p style="{OrderEmail.Paragraf()}">
              Здравей, {OrderEmail.Escape(fakti.Ime)}!
            </p>

            <p style="{OrderEmail.Paragraf()}">
              По поръчка {OrderEmail.Escape(fakti.Nomer)} е отбелязано връщане.
            </p>

            {prichina}

            <p style="{OrderEmail.Dreben()}">
              Ако връщането е с възстановяване на сумата, парите се връщат по
              същия път, по който са дошли. Обади се на 02 123 4567, ако нещо
              не е както го очакваш.
            </p>

            {Butonat(fakti.Vrazka, "Виж поръчката")}
            """);

        var tekst = new StringBuilder()
            .AppendLine($"Здравей, {fakti.Ime}!")
            .AppendLine()
            .AppendLine($"По поръчка {fakti.Nomer} е отбелязано връщане.")
            .AppendLine();

        if (!string.IsNullOrWhiteSpace(fakti.Prichina))
        {
            tekst.AppendLine($"Причина: {fakti.Prichina}").AppendLine();
        }

        tekst
            .AppendLine("Ако връщането е с възстановяване, парите се връщат по същия път.")
            .AppendLine()
            .AppendLine(fakti.Vrazka);

        return new EmailContent(ReturnedKind, zaglavie, html, tekst.ToString());
    }

    // --- Общо ------------------------------------------------------------------

    private static string Butonat(string vrazka, string nadpis) =>
        $"""
         <p style="{OrderEmail.Paragraf()}">
           <a href="{OrderEmail.Escape(vrazka)}"
              style="color:{OrderEmail.TamnoZlatno};font-weight:600;">{OrderEmail.Escape(nadpis)}</a>
         </p>
         """;
}
