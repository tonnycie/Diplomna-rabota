using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pero.Application.Common.Interfaces;
using Pero.Infrastructure.Email;

namespace Pero.Infrastructure.Jobs;

/// <summary>
/// Изпразва опашката. Върви на минута — забравена парола, която чака пет,
/// е безполезна.
/// </summary>
public class SendPendingEmailsJob
{
    private readonly IPeroDbContext _context;
    private readonly IEmailSender _sender;
    private readonly IDateTime _clock;
    private readonly EmailOptions _nastroyki;
    private readonly ILogger<SendPendingEmailsJob> _logger;

    public SendPendingEmailsJob(
        IPeroDbContext context,
        IEmailSender sender,
        IDateTime clock,
        IOptions<EmailOptions> nastroyki,
        ILogger<SendPendingEmailsJob> logger)
    {
        _context = context;
        _sender = sender;
        _clock = clock;
        _nastroyki = nastroyki.Value;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var sega = _clock.Now;
        var maksimum = _nastroyki.MaxAttempts;

        var chakashti = await _context.EmailOutbox
            .Where(pismo => pismo.SentAt == null
                && pismo.Attempts < maksimum
                && (pismo.NextAttemptAt == null || pismo.NextAttemptAt <= sega))
            .OrderBy(pismo => pismo.CreatedAt)
            .Take(_nastroyki.BatchSize)
            .ToListAsync(cancellationToken);

        if (chakashti.Count == 0)
        {
            return;
        }

        foreach (var pismo in chakashti)
        {
            try
            {
                await _sender.SendAsync(
                    pismo.To,
                    pismo.Subject,
                    pismo.HtmlBody,
                    pismo.TextBody,
                    cancellationToken);

                pismo.SentAt = _clock.Now;
                pismo.LastError = null;
            }
            catch (Exception greshka) when (greshka is not OperationCanceledException)
            {
                // Едно счупено писмо не бива да спира останалите в партидата,
                // затова грешката се улавя тук, а не около целия цикъл.
                pismo.Attempts++;
                pismo.LastError = Sakrati(greshka.Message);

                // Нарастващо изчакване: 1, 2, 4, 8, 16 минути. Пощенски
                // сървър, който отказва сега, обикновено отказва и след
                // секунда — а опитът всяка минута изглежда като атака.
                pismo.NextAttemptAt = _clock.Now.AddMinutes(Math.Pow(2, pismo.Attempts - 1));

                _logger.LogError(
                    greshka,
                    "Имейлът {Id} до {Polucatel} не беше изпратен (опит {Opit} от {Maksimum}).",
                    pismo.Id,
                    pismo.To,
                    pismo.Attempts,
                    maksimum);
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        var izprateni = chakashti.Count(pismo => pismo.IsSent);

        _logger.LogInformation(
            "Опашката: {Izprateni} изпратени от {Vzeti} взети.",
            izprateni,
            chakashti.Count);
    }

    private static string Sakrati(string soobshtenie) =>
        soobshtenie.Length <= 1024 ? soobshtenie : soobshtenie[..1024];
}
