using Pero.Application.Common.Models;

namespace Pero.Application.Users;

/// <summary>
/// Екранът „Роли“ (решение 8): ролите са записи с права по петте политики.
/// Вградените са системни и заключени; нови се създават, редактират и трият
/// оттук (триене — само ако никой я няма). Всяка промяна инвалидира кеша на
/// картата роля→политики и важи за следващата заявка, без нов вход.
/// </summary>
public interface IRoleService
{
    Task<IReadOnlyList<RoleRowDto>> ListAsync(CancellationToken cancellationToken = default);

    Task<Result<RoleRowDto>> CreateAsync(
        CreateRoleRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Само несистемна — системната дава 409 `roles.system_locked`.</summary>
    Task<Result<RoleRowDto>> UpdateAsync(
        Guid id,
        UpdateRoleRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Само несистемна без потребители — иначе 409 `roles.has_users`.</summary>
    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
