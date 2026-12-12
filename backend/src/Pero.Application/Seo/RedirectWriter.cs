using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Seo;

namespace Pero.Application.Seo;

public class RedirectWriter : IRedirectWriter
{
    private readonly IPeroDbContext _context;
    private readonly IDateTime _clock;

    /// <summary>
    /// Редовете, добавени в тази заявка. Нужни са, защото заявка към базата
    /// не вижда още неизпратените редове: смяната на адрес на марка пише
    /// пренасочване и за всяка нейна серия, а `FromPath` е уникален — без
    /// тази памет вторият запис със същия начален адрес би стигнал до
    /// индекса като дубликат.
    /// </summary>
    private readonly Dictionary<string, UrlRedirect> _dobaveni = new(StringComparer.Ordinal);

    public RedirectWriter(IPeroDbContext context, IDateTime clock)
    {
        _context = context;
        _clock = clock;
    }

    public async Task WriteAsync(
        string fromPath,
        string toPath,
        string reason,
        int statusCode = 301,
        CancellationToken cancellationToken = default)
    {
        if (string.Equals(fromPath, toPath, StringComparison.Ordinal))
        {
            return;
        }

        await MahniObratnotoAsync(toPath, cancellationToken);
        await SviyVerigataAsync(fromPath, toPath, cancellationToken);
        await ZapishiAsync(fromPath, toPath, reason, statusCode, cancellationToken);
    }

    /// <summary>
    /// Стъпка 1: пренасочване ОТ новия адрес. То е не само излишно, а и
    /// опасно — адресът пак е жив, а редът би пратил посетителя другаде,
    /// тоест в кръг. Маха се преди свиването на веригата, иначе то първо би
    /// го насочило към самия него.
    /// </summary>
    private async Task MahniObratnotoAsync(string toPath, CancellationToken cancellationToken)
    {
        var otBazata = await _context.UrlRedirects
            .Where(red => red.FromPath == toPath)
            .ToListAsync(cancellationToken);

        foreach (var red in otBazata)
        {
            _context.UrlRedirects.Remove(red);
        }

        if (_dobaveni.Remove(toPath, out var neizpraten))
        {
            _context.UrlRedirects.Remove(neizpraten);
        }
    }

    /// <summary>
    /// Стъпка 2: всичко, което сочеше към стария адрес, сега сочи направо
    /// към новия. Две пренасочвания едно след друго Google третира като
    /// загуба на сигнал.
    /// </summary>
    private async Task SviyVerigataAsync(
        string fromPath,
        string toPath,
        CancellationToken cancellationToken)
    {
        var verigi = await _context.UrlRedirects
            .Where(red => red.ToPath == fromPath)
            .ToListAsync(cancellationToken);

        foreach (var red in verigi)
        {
            red.ToPath = toPath;
        }

        foreach (var red in _dobaveni.Values)
        {
            if (string.Equals(red.ToPath, fromPath, StringComparison.Ordinal))
            {
                red.ToPath = toPath;
            }
        }
    }

    /// <summary>
    /// Стъпка 3: самият запис. Ако старият адрес вече е бил записван —
    /// адресът се връща напред-назад — редът се обновява, а не се дублира.
    /// `Reason` не се пипа при обновяване: причината описва защо този адрес е
    /// бил изоставен, а това не се променя от по-късна смяна.
    /// </summary>
    private async Task ZapishiAsync(
        string fromPath,
        string toPath,
        string reason,
        int statusCode,
        CancellationToken cancellationToken)
    {
        if (_dobaveni.TryGetValue(fromPath, out var neizpraten))
        {
            neizpraten.ToPath = toPath;

            return;
        }

        var sashtestvuvasht = await _context.UrlRedirects
            .FirstOrDefaultAsync(red => red.FromPath == fromPath, cancellationToken);

        if (sashtestvuvasht is not null)
        {
            sashtestvuvasht.ToPath = toPath;

            return;
        }

        var nov = new UrlRedirect
        {
            Id = Guid.CreateVersion7(),
            FromPath = fromPath,
            ToPath = toPath,
            Reason = reason,
            StatusCode = statusCode,
            CreatedAt = _clock.Now,
        };

        _context.UrlRedirects.Add(nov);
        _dobaveni[fromPath] = nov;
    }
}
