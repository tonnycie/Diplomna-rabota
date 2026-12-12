using Pero.Application.Common.Models;

namespace Pero.Application.Seo;

public interface ISitemapService
{
    /// <summary>
    /// Индексът: кои части има и кога се е променила всяка. Произходът идва
    /// от настройките, а подаденият е запасният — при празна настройка
    /// картата пак трябва да сочи към нещо, а заявката знае адреса си.
    /// </summary>
    Task<string> IndexAsync(string zapasenProizhod, CancellationToken cancellationToken = default);

    /// <summary>Една част. Отказва при непозната част, за да стане 404.</summary>
    Task<Result<string>> ChastAsync(
        string chast,
        string zapasenProizhod,
        CancellationToken cancellationToken = default);
}
