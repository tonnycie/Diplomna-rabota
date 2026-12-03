using Pero.Application.Common.Models;

namespace Pero.Application.Users;

public interface IUserService
{
    Task<PagedResult<UserListItemDto>> SearchAsync(
        UserQuery query,
        CancellationToken cancellationToken = default);

    Task<Result<UserDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Създава профил БЕЗ парола и праща покана. Профил без хеш не може да
    /// влезе, значи между създаването и приемането на поканата няма прозорец,
    /// в който някой друг да го ползва.
    /// </summary>
    Task<Result<UserDetailDto>> CreateAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Нова покана. Отказва, ако потребителят вече е задал парола — тогава
    /// пътят към нова е „Забравена парола“, не втора покана.
    /// </summary>
    Task<Result<bool>> ResendInviteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Име и роля. Смяната на роля отменя всички сесии.</summary>
    Task<Result<UserDetailDto>> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Включва или изключва профила. Идемпотентно. Изключването отменя
    /// сесиите веднага — иначе важи след дни.
    /// </summary>
    Task<Result<bool>> SetActiveAsync(
        Guid id,
        bool active,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Изхвърля потребителя от всички устройства, без да му пипа профила.
    /// За случаите „забравил е телефона си някъде“.
    /// </summary>
    Task<Result<bool>> RevokeSessionsAsync(Guid id, CancellationToken cancellationToken = default);
}
