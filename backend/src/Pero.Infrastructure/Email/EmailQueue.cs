using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Email;

namespace Pero.Infrastructure.Email;

public class EmailQueue : IEmailQueue
{
    /// <summary>Писмата за сигурност — те не минават през настройката.</summary>
    private const string SluzhebnaPredstavka = "user.";

    private readonly IPeroDbContext _context;
    private readonly IDateTime _clock;

    public EmailQueue(IPeroDbContext context, IDateTime clock)
    {
        _context = context;
        _clock = clock;
    }

    public async Task EnqueueAsync(
        string to,
        string kind,
        string subject,
        string htmlBody,
        string textBody,
        CancellationToken cancellationToken = default)
    {
        // Липсващ ред значи „включено“: нов вид писмо работи от първия ден.
        // Проверката е тук, а не в услугите, за да я получава всеки път на
        // нареждане — единичната смяна, масовата, витрината, складът.
        if (!kind.StartsWith(SluzhebnaPredstavka, StringComparison.Ordinal))
        {
            var izklyucheno = await _context.EmailSettings
                .AsNoTracking()
                .AnyAsync(red => red.Kind == kind && !red.Enabled, cancellationToken);

            if (izklyucheno)
            {
                return;
            }
        }

        _context.EmailOutbox.Add(new OutboxEmail
        {
            To = to,
            Kind = kind,
            Subject = subject,
            HtmlBody = htmlBody,
            TextBody = textBody,
            CreatedAt = _clock.Now,
        });
    }
}
