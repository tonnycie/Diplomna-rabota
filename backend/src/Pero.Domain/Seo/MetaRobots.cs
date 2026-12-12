namespace Pero.Domain.Seo;

/// <summary>
/// Фактите, от които се решава стойността на `meta robots`.
///
/// Записани като факти, а не като низ в мястото на рендиране, по две причини:
/// едното и също правило важи за категория, продукт и таг, а правилото се
/// сменя от настройка, която администраторът може да включи.
/// </summary>
public readonly record struct SeoRobotsFacts(
    bool Published,
    bool Filtered,
    bool IndexDrafts,
    bool IndexFiltered);

/// <summary>
/// Стойността на `meta robots` (решение Р54).
///
/// Google, насока за фасетна навигация (декември 2024): филтрираните и
/// сортираните варианти на един списък не бива да се индексират — с `noindex`
/// или блокирани в `robots.txt`. Връзките обаче се СЛЕДВАТ: „follow“ остава,
/// защото филтрираната страница пак е път към продуктите.
///
/// Черновата е друг случай: там няма нищо за обхождане, затова и „nofollow“.
/// </summary>
public static class MetaRobots
{
    public const string IndexFollow = "index, follow";

    public const string NoIndexFollow = "noindex, follow";

    public const string NoIndexNoFollow = "noindex, nofollow";

    public static string Reshi(SeoRobotsFacts fakti)
    {
        if (!fakti.Published && !fakti.IndexDrafts)
        {
            return NoIndexNoFollow;
        }

        if (fakti.Filtered && !fakti.IndexFiltered)
        {
            return NoIndexFollow;
        }

        return IndexFollow;
    }
}
