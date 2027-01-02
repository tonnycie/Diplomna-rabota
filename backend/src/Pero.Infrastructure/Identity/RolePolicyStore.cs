using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Pero.Application.Common.Interfaces;

namespace Pero.Infrastructure.Identity;

/// <summary>
/// Чете `RolePolicies` с кеш в паметта (решение 8). Без срок на живот:
/// картата се мени само от екрана „Роли“, а той инвалидира през
/// <see cref="Invalidate"/>. Процесът е един — друг няма кой да я смени.
/// </summary>
public class RolePolicyStore : IRolePolicyStore
{
    private const string Kluch = "rolite-i-pravata";

    private readonly IPeroDbContext _context;
    private readonly IMemoryCache _cache;

    public RolePolicyStore(IPeroDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlySet<string>>> RolesByPolicyAsync(
        CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(
                Kluch, out IReadOnlyDictionary<string, IReadOnlySet<string>>? karta)
            && karta is not null)
        {
            return karta;
        }

        // Без GetOrCreateAsync: при едновременни заявки той пак пуска
        // фабриката повече от веднъж, а две еднакви четения са безобидни.
        var redove = await _context.RolePolicies
            .AsNoTracking()
            .Join(
                _context.Roles,
                red => red.RoleId,
                rolya => rolya.Id,
                (red, rolya) => new { red.Policy, Rolya = rolya.Name! })
            .ToListAsync(cancellationToken);

        var novaKarta = (IReadOnlyDictionary<string, IReadOnlySet<string>>)redove
            .GroupBy(red => red.Policy, StringComparer.Ordinal)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => (IReadOnlySet<string>)grupa
                    .Select(red => red.Rolya)
                    .ToHashSet(StringComparer.Ordinal),
                StringComparer.Ordinal);

        _cache.Set(Kluch, novaKarta);

        return novaKarta;
    }

    public void Invalidate() => _cache.Remove(Kluch);
}
