using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Seo;

namespace Pero.Application.Seo;

public class RedirectService : IRedirectService
{
    /// <summary>
    /// Докъде се проследява верига, преди да приемем, че е цикъл. Десет е
    /// повече, отколкото магазинът някога ще направи: писателят от Етап 3
    /// свива веригите до един скок, тъй че дълга верига значи ръчно въведени
    /// редове един върху друг.
    /// </summary>
    private const int TavanNaVeriga = 10;

    private readonly IPeroDbContext _context;
    private readonly IRedirectWriter _pisatel;

    public RedirectService(IPeroDbContext context, IRedirectWriter pisatel)
    {
        _context = context;
        _pisatel = pisatel;
    }

    public async Task<PagedResult<RedirectItem>> GetAsync(
        RedirectQuery query,
        CancellationToken cancellationToken = default)
    {
        var zapitvane = _context.UrlRedirects.AsNoTracking();

        if (Prazno(query.Search) is { } tarsene)
        {
            zapitvane = zapitvane.Where(red =>
                red.FromPath.Contains(tarsene) || red.ToPath.Contains(tarsene));
        }

        if (query.Manual is { } rachni)
        {
            zapitvane = rachni
                ? zapitvane.Where(red => red.Reason == UrlRedirect.ReasonManual)
                : zapitvane.Where(red => red.Reason != UrlRedirect.ReasonManual);
        }

        var obshto = await zapitvane.CountAsync(cancellationToken);

        var stranica = Math.Max(1, query.Page);
        var razmer = Math.Clamp(query.PageSize, 1, 200);

        var redove = await zapitvane
            .OrderByDescending(red => red.CreatedAt)
            .ThenBy(red => red.FromPath)
            .Skip((stranica - 1) * razmer)
            .Take(razmer)
            .Select(red => new RedirectItem(
                red.Id,
                red.FromPath,
                red.ToPath,
                red.StatusCode,
                red.Reason,
                red.Reason == UrlRedirect.ReasonManual,
                red.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<RedirectItem>(redove, stranica, razmer, obshto);
    }

    public async Task<Result<RedirectItem>> CreateAsync(
        RedirectCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        var ot = Normalizirai(request.FromPath);
        var kam = Normalizirai(request.ToPath);

        if (string.Equals(ot, kam, StringComparison.Ordinal))
        {
            return Result<RedirectItem>.Failure(
                "redirect.from_equals_to",
                "Адресът не може да сочи към себе си.");
        }

        if (await _context.UrlRedirects.AnyAsync(red => red.FromPath == ot, cancellationToken))
        {
            // Тихото презаписване е онова, което прави автоматичният път, и
            // там е вярно: slug-ът се е сменил и старият ред е остарял. Тук
            // човекът не вижда какво е имало — затова отказ, не замяна.
            return Result<RedirectItem>.Failure(
                "redirect.from_taken",
                $"Вече има пренасочване от „{ot}“.");
        }

        var krayna = await KraynaCelAsync(kam, cancellationToken);

        if (krayna is null || string.Equals(krayna, ot, StringComparison.Ordinal))
        {
            // Цикълът не е теоретичен: при пренесен сайт списъкът идва от
            // чужда таблица и двете посоки често са вътре.
            return Result<RedirectItem>.Failure(
                "redirect.cycle",
                $"Пренасочването от „{ot}“ към „{kam}“ затваря цикъл.");
        }

        var kod = request.StatusCode ?? 301;

        // Веригата се свива и тук: ако целта сама се пренасочва нататък,
        // записваме крайния адрес. Google следва до десет скока, но всеки
        // скок е загубено време за посетителя.
        await _pisatel.WriteAsync(ot, krayna, UrlRedirect.ReasonManual, kod, cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);

        var red = await _context.UrlRedirects
            .AsNoTracking()
            .Where(zapis => zapis.FromPath == ot)
            .Select(zapis => new RedirectItem(
                zapis.Id,
                zapis.FromPath,
                zapis.ToPath,
                zapis.StatusCode,
                zapis.Reason,
                zapis.Reason == UrlRedirect.ReasonManual,
                zapis.CreatedAt))
            .FirstAsync(cancellationToken);

        return Result<RedirectItem>.Success(red);
    }

    public async Task<Result<bool>> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var red = await _context.UrlRedirects
            .FirstOrDefaultAsync(zapis => zapis.Id == id, cancellationToken);

        if (red is null)
        {
            return Result<bool>.Failure("redirect.not_found", "Няма такова пренасочване.");
        }

        _context.UrlRedirects.Remove(red);

        await _context.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }

    // --- Помощници --------------------------------------------------------

    /// <summary>
    /// Проследява веригата от подадения адрес и връща крайния. Null значи
    /// цикъл или верига над тавана — и в двата случая новият ред не бива да
    /// се записва.
    /// </summary>
    private async Task<string?> KraynaCelAsync(string nachalo, CancellationToken cancellationToken)
    {
        var minati = new HashSet<string>(StringComparer.Ordinal) { nachalo };
        var tekusht = nachalo;

        for (var skok = 0; skok < TavanNaVeriga; skok++)
        {
            var sledvasht = await _context.UrlRedirects
                .AsNoTracking()
                .Where(red => red.FromPath == tekusht)
                .Select(red => red.ToPath)
                .FirstOrDefaultAsync(cancellationToken);

            if (sledvasht is null)
            {
                return tekusht;
            }

            if (!minati.Add(sledvasht))
            {
                return null;
            }

            tekusht = sledvasht;
        }

        return null;
    }

    /// <summary>
    /// Адресът, както го пази таблицата: с водеща черта, без крайна, с малки
    /// букви. Пренесеният сайт носи адреси, писани на ръка от хора — а
    /// посредникът сравнява точно.
    /// </summary>
    private static string Normalizirai(string pat)
    {
        var izchisten = (pat ?? string.Empty).Trim().ToLowerInvariant();

        if (izchisten.Length > 1)
        {
            izchisten = izchisten.TrimEnd('/');
        }

        return izchisten.Length == 0 ? "/" : izchisten;
    }

    private static string? Prazno(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();
}
