using Microsoft.AspNetCore.Authorization;
using Pero.Application.Common.Interfaces;

namespace Pero.Api.Services;

/// <summary>Изискване „потребителят удовлетворява политиката“ (решение 8).</summary>
public sealed class RolePolicyRequirement : IAuthorizationRequirement
{
    public RolePolicyRequirement(string policy) => Policy = policy;

    public string Policy { get; }
}

/// <summary>
/// Оценява политиките срещу картата роля→политики от базата (решение 8).
/// Токенът носи само РОЛЯТА; кое право има тя, се чете тук при всяка заявка
/// (с кеш) — затова промяна на права важи веднага, без нов вход, а сесиите
/// не се отменят. Същата проверка минава и през /api/auth/permissions, така
/// че панелът и [Authorize] не могат да се разминат.
/// </summary>
public class RolePolicyHandler : AuthorizationHandler<RolePolicyRequirement>
{
    private readonly IRolePolicyStore _store;

    public RolePolicyHandler(IRolePolicyStore store)
    {
        _store = store;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        RolePolicyRequirement requirement)
    {
        var karta = await _store.RolesByPolicyAsync();

        if (karta.TryGetValue(requirement.Policy, out var roli)
            && roli.Any(context.User.IsInRole))
        {
            context.Succeed(requirement);
        }
    }
}
