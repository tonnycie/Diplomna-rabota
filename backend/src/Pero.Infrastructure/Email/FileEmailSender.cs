using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pero.Application.Common.Interfaces;

namespace Pero.Infrastructure.Email;

/// <summary>
/// Записва всеки имейл като `.eml` файл вместо да го праща. Файлът е истински
/// MIME документ — отваря се с двоен клик в Outlook или Thunderbird и изглежда
/// точно както би изглеждал в пощата на получателя.
/// Така цялата верига — покана, нулиране на парола — се проверява без SMTP
/// сметка, без интернет и без да се притесняваме, че демото за защитата ще
/// изпрати писмо на истински адрес.
/// </summary>
public class FileEmailSender : IEmailSender
{
    // MIME иска CRLF, независимо на какво върви приложението.
    private const string Krai = "\r\n";

    private readonly EmailOptions _nastroyki;
    private readonly ILogger<FileEmailSender> _logger;

    public FileEmailSender(IOptions<EmailOptions> nastroyki, ILogger<FileEmailSender> logger)
    {
        _nastroyki = nastroyki.Value;
        _logger = logger;
    }

    public async Task SendAsync(
        string to,
        string subject,
        string htmlBody,
        string textBody,
        CancellationToken cancellationToken = default)
    {
        var papka = Path.GetFullPath(_nastroyki.PickupDirectory);

        Directory.CreateDirectory(papka);

        // Времето напред в името, за да се подреждат по азбучен ред така,
        // както са изпратени.
        var ime = string.Format(
            CultureInfo.InvariantCulture,
            "{0:yyyyMMdd-HHmmss}-{1:N}.eml",
            DateTimeOffset.UtcNow,
            Guid.CreateVersion7());

        var pat = Path.Combine(papka, ime);

        await File.WriteAllTextAsync(
            pat,
            Sglobi(to, subject, htmlBody, textBody),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            cancellationToken);

        _logger.LogInformation("Имейл до {Polucatel} е записан като {Fayl}.", to, pat);
    }

    private string Sglobi(string to, string subject, string htmlBody, string textBody)
    {
        var granica = "pero-" + Guid.CreateVersion7().ToString("N");
        var pismo = new StringBuilder();

        pismo.Append("From: ").Append(KodiranoZaglavie(_nastroyki.FromName))
            .Append(" <").Append(_nastroyki.FromAddress).Append('>').Append(Krai);

        pismo.Append("To: ").Append(to).Append(Krai);
        pismo.Append("Subject: ").Append(KodiranoZaglavie(subject)).Append(Krai);

        pismo.Append("Date: ")
            .Append(DateTimeOffset.UtcNow.ToString("r", CultureInfo.InvariantCulture))
            .Append(Krai);

        pismo.Append("MIME-Version: 1.0").Append(Krai);

        // multipart/alternative: двете тела са едно и също писмо в два вида,
        // а четецът избира което може да покаже.
        pismo.Append("Content-Type: multipart/alternative; boundary=\"")
            .Append(granica).Append('"').Append(Krai);

        pismo.Append(Krai);

        DobaviChast(pismo, granica, "text/plain", textBody);
        DobaviChast(pismo, granica, "text/html", htmlBody);

        pismo.Append("--").Append(granica).Append("--").Append(Krai);

        return pismo.ToString();
    }

    private static void DobaviChast(
        StringBuilder pismo,
        string granica,
        string vid,
        string sadarzhanie)
    {
        pismo.Append("--").Append(granica).Append(Krai);
        pismo.Append("Content-Type: ").Append(vid).Append("; charset=utf-8").Append(Krai);
        pismo.Append("Content-Transfer-Encoding: base64").Append(Krai);
        pismo.Append(Krai);

        // Base64 на редове по 76 знака, както иска RFC 2045. Един дълъг ред
        // минава през някои сървъри нарязан, и тялото се губи.
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(sadarzhanie));

        for (var nachalo = 0; nachalo < base64.Length; nachalo += 76)
        {
            var dalzhina = Math.Min(76, base64.Length - nachalo);

            pismo.Append(base64.AsSpan(nachalo, dalzhina)).Append(Krai);
        }

        pismo.Append(Krai);
    }

    /// <summary>
    /// Кирилицата в заглавка иска MIME encoded-word (RFC 2047). Без него
    /// „Нулиране на паролата“ пристига като поредица въпросителни знаци.
    /// </summary>
    private static string KodiranoZaglavie(string stoynost) =>
        "=?UTF-8?B?" + Convert.ToBase64String(Encoding.UTF8.GetBytes(stoynost)) + "?=";
}
