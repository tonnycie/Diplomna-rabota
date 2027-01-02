using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pero.Application.Common.Interfaces;
using Pero.Application.Email;
using Pero.Application.Stock;
using Pero.Domain.Common;

namespace Pero.Infrastructure.Jobs;

/// <summary>
/// Дневното напомняне за ниска наличност (Етап 13, Ф2.2).
///
/// **Едно писмо със списък, веднъж дневно.** Известяване в мига, в който
/// бройките паднат под прага, би значело писмо по средата на всяка поръчка —
/// и търговец, който ги е сложил в папка „по-късно“ още първата седмица.
///
/// **Пази се кой ден е пратено** — не кои редове са били в него. Разликата е
/// практическа: списък, който се помни, би мълчал за вариант, който пак е
/// паднал под прага след презареждане, а точно това е случаят, който трябва
/// да се каже. Пази се в `SiteSettings`, защото е едно число и не заслужава
/// таблица.
///
/// Получателите са администраторите и управителите — хората, които могат да
/// поръчат стока. Редакторът не получава: той няма какво да направи с
/// числото.
/// </summary>
public class LowStockNoticeJob
{
    /// <summary>Ключът, под който се пази денят на последното писмо.</summary>
    public const string KlyuchPosledno = "Shop.LowStockNoticeSentOn";

    private readonly IPeroDbContext _context;
    private readonly IStockService _sklad;
    private readonly IEmailQueue _pisma;
    private readonly IAppUrls _urls;
    private readonly IDateTime _clock;
    private readonly ILogger<LowStockNoticeJob> _logger;

    public LowStockNoticeJob(
        IPeroDbContext context,
        IStockService sklad,
        IEmailQueue pisma,
        IAppUrls urls,
        IDateTime clock,
        ILogger<LowStockNoticeJob> logger)
    {
        _context = context;
        _sklad = sklad;
        _pisma = pisma;
        _urls = urls;
        _clock = clock;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var dnes = DateOnly.FromDateTime(_clock.Now.UtcDateTime).ToString("yyyy-MM-dd");

        var posledno = await _context.SiteSettings
            .AsNoTracking()
            .Where(red => red.Key == KlyuchPosledno)
            .Select(red => red.Value)
            .FirstOrDefaultAsync(cancellationToken);

        // Задачата може да бъде пусната и ръчно от Hangfire. Втори пробег в
        // същия ден не праща второ писмо: напомняне, получено два пъти, учи
        // човека да не го чете.
        if (posledno == dnes)
        {
            return;
        }

        var redove = await _sklad.LowStockAsync(cancellationToken);

        if (redove.Count == 0)
        {
            // Мълчание при празен списък. Писмо „нищо не привършва“ е точно
            // онова, което прави следващото писмо невидимо.
            await ZapishiDenyaAsync(dnes, cancellationToken);

            return;
        }

        var poluchateli = await PoluchateliAsync(cancellationToken);

        if (poluchateli.Count == 0)
        {
            _logger.LogWarning(
                "Има {Broy} варианта под прага, но няма на кого да се прати писмо.",
                redove.Count);

            return;
        }

        var pismo = LowStockEmail.Sglobi(redove, _urls.Stock());

        foreach (var poluchatel in poluchateli)
        {
            await _pisma.EnqueueAsync(poluchatel, pismo.Kind, pismo.Subject, pismo.HtmlBody, pismo.TextBody, cancellationToken);
        }

        await ZapishiDenyaAsync(dnes, cancellationToken);

        _logger.LogInformation(
            "Напомняне за ниска наличност: {Broy} варианта до {Poluchateli} получателя.",
            redove.Count,
            poluchateli.Count);
    }

    /// <summary>
    /// Администраторите и управителите — по роля, не по списък в настройка.
    ///
    /// Списък в настройка остарява при първото напускане и мълчи точно
    /// тогава, когато трябва да говори.
    /// </summary>
    private async Task<IReadOnlyList<string>> PoluchateliAsync(CancellationToken cancellationToken)
    {
        var roli = new[] { Roles.Administrator, Roles.Manager };

        return await (
            from potrebitel in _context.Users.AsNoTracking()
            join vrazka in _context.UserRoles.AsNoTracking()
                on potrebitel.Id equals vrazka.UserId
            join rolya in _context.Roles.AsNoTracking()
                on vrazka.RoleId equals rolya.Id
            where potrebitel.IsActive
                && potrebitel.Email != null
                && rolya.Name != null
                && roli.Contains(rolya.Name)
            select potrebitel.Email!)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    private async Task ZapishiDenyaAsync(string den, CancellationToken cancellationToken)
    {
        var red = await _context.SiteSettings
            .FirstOrDefaultAsync(nastroyka => nastroyka.Key == KlyuchPosledno, cancellationToken);

        if (red is null)
        {
            _context.SiteSettings.Add(new Domain.Settings.SiteSetting
            {
                Key = KlyuchPosledno,
                Value = den,
            });
        }
        else
        {
            red.Value = den;
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}
