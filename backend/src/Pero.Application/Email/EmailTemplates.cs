using System.Globalization;
using System.Net;

namespace Pero.Application.Email;

/// <summary>
/// Текстовете на писмата. Държат се тук, а не в услугите, защото едно и също
/// писмо се праща от две места (нулиране по заявка и покана от админа) и
/// защото текстът се чете и поправя по-лесно, когато е на едно място.
/// Уеб шрифтовете не работят в поща, затова оформлението стъпва на системни
/// шрифтове, а цветовете са от палитрата на магазина.
/// </summary>
public static class EmailTemplates
{
    public const string PasswordResetKind = "user.password_reset";
    public const string PasswordChangedKind = "user.password_changed";
    public const string InviteKind = "user.invite";
    public const string ConfirmEmailKind = "user.confirm_email";

    private const string Mastilo = "#141413";
    private const string VtoriTekst = "#6E675C";
    private const string Liniya = "#E2DCCF";
    private const string Karta = "#FBF9F4";
    private const string Zlatno = "#9C7A33";
    private const string TamnoZlatno = "#7A5F26";

    private const string Zaglavnishrift = "Georgia,'Times New Roman',serif";
    private const string Tekstovishrift = "-apple-system,'Segoe UI',Roboto,Arial,sans-serif";

    private const string Paragraf =
        "margin:0 0 16px;font-size:16px;line-height:1.6;color:" + Mastilo + ";";

    private const string DrebenTekst =
        "margin:0 0 12px;font-size:14px;line-height:1.6;color:" + VtoriTekst + ";";

    private static readonly CultureInfo BgKultura = CultureInfo.GetCultureInfo("bg-BG");

    public static EmailContent PasswordReset(string vrazka, TimeSpan zhivot)
    {
        var srok = Srok(zhivot);

        var html = Stranica(
            "Нова парола",
            $"""
             <p style="{Paragraf}">Получихме заявка за нова парола за профила ви в административния панел на „Перо“.</p>
             {Buton(vrazka, "Задаване на нова парола")}
             <p style="{DrebenTekst}">Връзката важи {srok} и може да се използва само веднъж.</p>
             <p style="{DrebenTekst}">Ако заявката не е от вас, не правете нищо — паролата ви остава същата.</p>
             """);

        var tekst = $"""
            Нова парола за „Перо“

            Получихме заявка за нова парола за профила ви в административния панел.

            Отворете тази връзка, за да зададете нова:
            {vrazka}

            Връзката важи {srok} и може да се използва само веднъж.

            Ако заявката не е от вас, не правете нищо — паролата ви остава същата.
            """;

        return new EmailContent(PasswordResetKind, "Нова парола за „Перо“", html, tekst);
    }

    public static EmailContent PasswordChanged(DateTimeOffset kogato, string? ip)
    {
        var kogaTekst = kogato.ToLocalTime().ToString("dd.MM.yyyy HH:mm", BgKultura);
        var otKadeTekst = string.IsNullOrWhiteSpace(ip) ? "неизвестен адрес" : ip;

        // Известието нарочно няма бутон. Писмо за сигурност с връзка в себе си
        // учи получателя да натиска връзки в писма за сигурност — а точно това
        // прави фишингът убедителен.
        var html = Stranica(
            "Паролата ви беше сменена",
            $"""
             <p style="{Paragraf}">Паролата за профила ви в административния панел на „Перо“ беше сменена на {Escape(kogaTekst)} от {Escape(otKadeTekst)}.</p>
             <p style="{Paragraf}">Останалите ви отворени сесии бяха прекратени.</p>
             <p style="{DrebenTekst}">Ако не сте го направили вие, свържете се с администратора веднага — някой има достъп до профила ви.</p>
             """);

        var tekst = $"""
            Паролата ви беше сменена

            Паролата за профила ви в административния панел на „Перо“ беше
            сменена на {kogaTekst} от {otKadeTekst}.

            Останалите ви отворени сесии бяха прекратени.

            Ако не сте го направили вие, свържете се с администратора веднага —
            някой има достъп до профила ви.
            """;

        return new EmailContent(
            PasswordChangedKind,
            "Паролата ви за „Перо“ беше сменена",
            html,
            tekst);
    }

    public static EmailContent Invite(string vrazka, string otKogo, TimeSpan zhivot)
    {
        var srok = Srok(zhivot);

        var html = Stranica(
            "Добре дошли в „Перо“",
            $"""
             <p style="{Paragraf}">{Escape(otKogo)} ви създаде профил в административния панел на „Перо“.</p>
             <p style="{Paragraf}">За да влезете, задайте своя парола. Никой друг не я вижда — включително човекът, който ви е поканил.</p>
             {Buton(vrazka, "Задаване на парола")}
             <p style="{DrebenTekst}">Връзката важи {srok}. Ако изтече, поискайте нова покана.</p>
             """);

        var tekst = $"""
            Добре дошли в „Перо“

            {otKogo} ви създаде профил в административния панел.

            За да влезете, задайте своя парола на тази връзка:
            {vrazka}

            Никой друг не я вижда — включително човекът, който ви е поканил.

            Връзката важи {srok}. Ако изтече, поискайте нова покана.
            """;

        return new EmailContent(InviteKind, "Профил в „Перо“", html, tekst);
    }

    /// <summary>
    /// Потвърждение на имейла при регистрация от витрината (Етап 9).
    ///
    /// Писмото НЕ казва „потвърдете, за да можете да пазарувате“: входът
    /// работи и без потвърждение (Р85), а обещание за блокировка, която я
    /// няма, е лъжа, която клиентът ще забележи.
    /// </summary>
    public static EmailContent ConfirmEmail(string vrazka, TimeSpan zhivot)
    {
        var srok = Srok(zhivot);

        var html = Stranica(
            "Потвърдете имейла си",
            $"""
             <p style="{Paragraf}">Благодарим, че си създадохте профил в „Перо“.</p>
             <p style="{Paragraf}">Остава да потвърдите, че този имейл е ваш. Така ще получавате потвържденията за поръчките си и ще можете да възстановите паролата си, ако я забравите.</p>
             {Buton(vrazka, "Потвърждаване на имейла")}
             <p style="{DrebenTekst}">Връзката важи {srok}. Ако изтече, поискайте нова от профила си.</p>
             <p style="{DrebenTekst}">Ако не сте се регистрирали вие, не правете нищо — профил без потвърден имейл не получава писма от нас.</p>
             """);

        var tekst = $"""
            Потвърдете имейла си

            Благодарим, че си създадохте профил в „Перо“.

            Остава да потвърдите, че този имейл е ваш:
            {vrazka}

            Така ще получавате потвържденията за поръчките си и ще можете да
            възстановите паролата си, ако я забравите.

            Връзката важи {srok}. Ако изтече, поискайте нова от профила си.

            Ако не сте се регистрирали вие, не правете нищо.
            """;

        return new EmailContent(
            ConfirmEmailKind,
            "Потвърдете имейла си за „Перо“",
            html,
            tekst);
    }

    private static string Srok(TimeSpan zhivot) => zhivot.TotalHours switch
    {
        >= 24 => $"{(int)zhivot.TotalDays} " + (zhivot.TotalDays >= 2 ? "дни" : "ден"),
        >= 2 => $"{(int)zhivot.TotalHours} часа",
        >= 1 => "един час",
        _ => $"{(int)zhivot.TotalMinutes} минути",
    };

    private static string Buton(string vrazka, string nadpis) =>
        $"""
         <table role="presentation" cellpadding="0" cellspacing="0" style="margin:24px 0;">
           <tr><td style="background:{Zlatno};border-radius:2px;">
             <a href="{Escape(vrazka)}" style="display:inline-block;padding:14px 28px;font-size:16px;font-weight:600;color:#FFFFFF;text-decoration:none;">{Escape(nadpis)}</a>
           </td></tr>
         </table>
         <p style="{DrebenTekst}">Ако бутонът не работи, копирайте този адрес в браузъра:<br><span style="color:{TamnoZlatno};word-break:break-all;">{Escape(vrazka)}</span></p>
         """;

    /// <summary>
    /// Общата рамка. Таблица, а не div-ове: пощенските четци пренебрегват
    /// голяма част от CSS, а таблица с ширина се подрежда навсякъде.
    /// </summary>
    private static string Stranica(string zaglavie, string sadarzhanie) =>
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
                 <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:560px;background:#FFFFFF;border:1px solid {Liniya};border-radius:2px;">
                   <tr>
                     <td style="padding:32px 32px 8px;font-family:{Zaglavnishrift};">
                       <p style="margin:0 0 24px;font-size:20px;letter-spacing:0.08em;text-transform:uppercase;color:{TamnoZlatno};">Перо</p>
                       <h1 style="margin:0 0 20px;font-size:26px;line-height:1.3;font-weight:500;color:{Mastilo};">{Escape(zaglavie)}</h1>
                     </td>
                   </tr>
                   <tr>
                     <td style="padding:0 32px 32px;font-family:{Tekstovishrift};">
                       {sadarzhanie}
                     </td>
                   </tr>
                   <tr>
                     <td style="padding:20px 32px;border-top:1px solid {Liniya};font-family:{Tekstovishrift};">
                       <p style="margin:0;font-size:13px;line-height:1.6;color:{VtoriTekst};">Това писмо е изпратено автоматично. Не отговаряйте на него.</p>
                     </td>
                   </tr>
                 </table>
               </td>
             </tr>
           </table>
         </body>
         </html>
         """;

    /// <summary>
    /// Всичко, което влиза в HTML-а, минава оттук. Имейл с кавичка в себе си
    /// иначе чупи атрибута и отваря писмото за вмъкване на чужда разметка.
    /// </summary>
    private static string Escape(string stoynost) => WebUtility.HtmlEncode(stoynost);
}
