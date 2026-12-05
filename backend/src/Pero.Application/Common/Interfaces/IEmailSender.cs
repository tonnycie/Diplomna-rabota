namespace Pero.Application.Common.Interfaces;

/// <summary>
/// Самото изпращане. Отделено от опашката, за да може доставчикът да се
/// смени, без да се пипа нищо друго: в разработка пише `.eml` файлове на
/// диска, а SMTP влиза в Етап 23, когато има истинска сметка.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(
        string to,
        string subject,
        string htmlBody,
        string textBody,
        CancellationToken cancellationToken = default);
}
