namespace Pero.Application.Common.Interfaces;

/// <summary>
/// Картата роля→политики от базата (решение 8), с кеш. Политиките при всяка
/// заявка се оценяват на сървъра срещу тази карта: токенът носи само ролята,
/// затова промяна на права важи веднага, без нов вход и без свалени сесии.
/// </summary>
public interface IRolePolicyStore
{
    /// <summary>Кои роли удовлетворяват всяка политика: политика → роли.</summary>
    Task<IReadOnlyDictionary<string, IReadOnlySet<string>>> RolesByPolicyAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Вика се при ВСЯКА промяна по роли или права — следващата заявка чете
    /// наново от базата.
    /// </summary>
    void Invalidate();
}
