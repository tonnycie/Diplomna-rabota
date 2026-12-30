using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Application.Common.Models;
using Pero.Domain.Audit;
using Pero.Domain.Common;
using Pero.Domain.Identity;

namespace Pero.Application.Users;

public class RoleService : IRoleService
{
    private const string NyamaYa = "Ролята не е намерена.";

    private readonly IPeroDbContext _context;
    private readonly RoleManager<AppRole> _roleManager;
    private readonly IRolePolicyStore _store;
    private readonly IAuditLog _audit;

    public RoleService(
        IPeroDbContext context,
        RoleManager<AppRole> roleManager,
        IRolePolicyStore store,
        IAuditLog audit)
    {
        _context = context;
        _roleManager = roleManager;
        _store = store;
        _audit = audit;
    }

    public async Task<IReadOnlyList<RoleRowDto>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        // Броят хора и правата идват с подзаявки в същия SQL — екранът прави
        // една заявка, не по една на роля.
        var redove = await _context.Roles
            .AsNoTracking()
            .OrderByDescending(rolya => rolya.IsSystem)
            .ThenBy(rolya => rolya.Name)
            .Select(rolya => new
            {
                rolya.Id,
                rolya.Name,
                rolya.Description,
                rolya.IsSystem,
                UsersCount = _context.UserRoles.Count(vrazka => vrazka.RoleId == rolya.Id),
                Policies = _context.RolePolicies
                    .Where(red => red.RoleId == rolya.Id)
                    .Select(red => red.Policy)
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return redove
            .Select(rolya => new RoleRowDto(
                rolya.Id,
                rolya.Name ?? string.Empty,
                rolya.Description,
                rolya.IsSystem,
                rolya.UsersCount,
                Podredeni(rolya.Policies)))
            .ToList();
    }

    public async Task<Result<RoleRowDto>> CreateAsync(
        CreateRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        var prava = PochisteniPrava(request.Policies);

        if (prava is null)
        {
            return Result<RoleRowDto>.Failure(
                "roles.unknown_policy",
                "Има непознато право. Правата са петте политики на панела.");
        }

        var rolya = new AppRole(request.Name.Trim())
        {
            Description = Podrezhi(request.Description),

            // Създадената от екрана роля е несистемна по определение —
            // системни са само вградените от сееда.
            IsSystem = false,
        };

        // RoleManager пази уникалното име и празното име; отказът идва с
        // българско съобщение от PeroIdentityErrorDescriber.
        var sazdadena = await _roleManager.CreateAsync(rolya);

        if (!sazdadena.Succeeded)
        {
            return Result<RoleRowDto>.Failure("roles.create_failed", Opisaniya(sazdadena));
        }

        foreach (var pravo in prava)
        {
            _context.RolePolicies.Add(new RolePolicy { RoleId = rolya.Id, Policy = pravo });
        }

        _audit.Add(
            AuditActions.RoleCreated,
            entityType: AppRole.AuditType,
            entityId: rolya.Id.ToString(),
            changes: new { ime = rolya.Name, prava });

        await _context.SaveChangesAsync(cancellationToken);

        // Нова роля още няма потребители, но картата се чисти за всеки
        // случай — евтино е, а забравена инвалидация се дебъгва трудно.
        _store.Invalidate();

        return Result<RoleRowDto>.Success(
            new RoleRowDto(rolya.Id, rolya.Name!, rolya.Description, false, 0, Podredeni(prava)));
    }

    public async Task<Result<RoleRowDto>> UpdateAsync(
        Guid id,
        UpdateRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        var prava = PochisteniPrava(request.Policies);

        if (prava is null)
        {
            return Result<RoleRowDto>.Failure(
                "roles.unknown_policy",
                "Има непознато право. Правата са петте политики на панела.");
        }

        var rolya = await _context.Roles
            .Include(red => red.Policies)
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (rolya is null)
        {
            return Result<RoleRowDto>.Failure("roles.not_found", NyamaYa);
        }

        if (rolya.IsSystem)
        {
            return Result<RoleRowDto>.Failure(
                "roles.system_locked",
                "Вградените роли са заключени: нито името, нито правата им се сменят.");
        }

        var predi = rolya.Policies.Select(red => red.Policy).OrderBy(p => p, StringComparer.Ordinal).ToArray();

        rolya.Description = Podrezhi(request.Description);

        // Заместване, не сливане: екранът праща пълния набор отметки.
        foreach (var staro in rolya.Policies.Where(red => !prava.Contains(red.Policy)).ToList())
        {
            _context.RolePolicies.Remove(staro);
        }

        foreach (var novo in prava.Where(p => rolya.Policies.All(red => red.Policy != p)))
        {
            _context.RolePolicies.Add(new RolePolicy { RoleId = rolya.Id, Policy = novo });
        }

        _audit.Add(
            AuditActions.RoleUpdated,
            entityType: AppRole.AuditType,
            entityId: rolya.Id.ToString(),
            changes: new { ime = rolya.Name, predi, sled = prava });

        await _context.SaveChangesAsync(cancellationToken);

        // Промяната важи за СЛЕДВАЩИТЕ заявки веднага: токенът носи само
        // ролята, а политиката се оценява на сървъра при всяка заявка.
        // Сесиите нарочно не се отменят.
        _store.Invalidate();

        var hora = await _context.UserRoles.CountAsync(
            vrazka => vrazka.RoleId == rolya.Id, cancellationToken);

        return Result<RoleRowDto>.Success(new RoleRowDto(
            rolya.Id, rolya.Name!, rolya.Description, false, hora, Podredeni(prava)));
    }

    public async Task<Result<bool>> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var rolya = await _context.Roles
            .FirstOrDefaultAsync(red => red.Id == id, cancellationToken);

        if (rolya is null)
        {
            return Result<bool>.Failure("roles.not_found", NyamaYa);
        }

        if (rolya.IsSystem)
        {
            return Result<bool>.Failure(
                "roles.system_locked",
                "Вградените роли са заключени и не се трият.");
        }

        var hora = await _context.UserRoles
            .CountAsync(vrazka => vrazka.RoleId == id, cancellationToken);

        if (hora > 0)
        {
            return Result<bool>.Failure(
                "roles.has_users",
                $"Ролята се носи от {hora} потребител(и). Първо им дай друга роля.");
        }

        // Правата падат по каскадата на RolePolicies.
        var iztrita = await _roleManager.DeleteAsync(rolya);

        if (!iztrita.Succeeded)
        {
            return Result<bool>.Failure("roles.delete_failed", Opisaniya(iztrita));
        }

        _audit.Add(
            AuditActions.RoleDeleted,
            entityType: AppRole.AuditType,
            entityId: id.ToString(),
            changes: new { ime = rolya.Name });

        await _context.SaveChangesAsync(cancellationToken);

        _store.Invalidate();

        return Result<bool>.Success(true);
    }

    /// <summary>
    /// Подрязва и проверява правата срещу петте политики. Null значи
    /// непознато право. Дублите се сливат — две еднакви отметки не са грешка.
    /// </summary>
    private static string[]? PochisteniPrava(string[] policies)
    {
        var chisti = policies
            .Select(pravo => pravo.Trim())
            .Where(pravo => pravo.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return chisti.All(pravo => Policies.All.Contains(pravo, StringComparer.Ordinal))
            ? chisti
            : null;
    }

    /// <summary>В реда на Policies.All — екранът ги показва еднакво подредени.</summary>
    private static IReadOnlyList<string> Podredeni(IEnumerable<string> prava) =>
        prava.OrderBy(pravo => Array.IndexOf(Policies.All, pravo)).ToList();

    private static string? Podrezhi(string? stoynost) =>
        string.IsNullOrWhiteSpace(stoynost) ? null : stoynost.Trim();

    private static string Opisaniya(IdentityResult rezultat) =>
        string.Join(" ", rezultat.Errors.Select(greshka => greshka.Description));
}
