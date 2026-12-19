using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Carts;

namespace Pero.Infrastructure.Jobs;

/// <summary>
/// Изтрива изтеклите колички на ГОСТИ (Етап 10, Р100).
///
/// Количката на влязъл клиент не изтича: тя е негова вещ, не следа от
/// посещение. Затова филтърът е `UserId == null` — и това е единствената
/// проверка, която пази задачата да не трие чужди данни.
///
/// Веднъж дневно, не на час: количка, изтекла преди час, не вреди на никого, а
/// задача, която върви всяка минута, държи индекса буден без причина.
///
/// Редовете падат с количката по каскада (`CartItems` → `Carts`), значи тук се
/// трият само количките.
/// </summary>
public class CleanUpExpiredCartsJob
{
    private readonly IPeroDbContext _context;
    private readonly IDateTime _clock;
    private readonly ILogger<CleanUpExpiredCartsJob> _logger;

    public CleanUpExpiredCartsJob(
        IPeroDbContext context,
        IDateTime clock,
        ILogger<CleanUpExpiredCartsJob> logger)
    {
        _context = context;
        _clock = clock;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var predel = _clock.Now.AddDays(-CartLimits.DniZhivotNaGost);

        var iztriti = await _context.Carts
            .Where(kolichka => kolichka.UserId == null && kolichka.LastActivityAt < predel)
            .ExecuteDeleteAsync(cancellationToken);

        if (iztriti > 0)
        {
            _logger.LogInformation(
                "Изтрити {Broy} изтекли гост-колички (без промяна от {Predel:yyyy-MM-dd}).",
                iztriti,
                predel);
        }
    }
}
