using Pero.Application.Common.Models;
using Pero.Domain.Seo;

namespace Pero.Application.Seo;

/// <summary>
/// SEO настройките: шаблоните, данните за разметката, `robots.txt` и двата
/// предпазителя за индексиране (Етап 6.2).
///
/// Чете се от два места — екрана в панела и рендирането на витрината — затова
/// е услуга, а не четене на `SiteSettings` на място. Рендирането иска
/// попълнен шаблон при всяка страница; екранът иска и позволените променливи,
/// и стойностите по подразбиране.
/// </summary>
public interface ISeoSettingsService
{
    Task<SeoSettings> GetAsync(CancellationToken cancellationToken = default);

    Task<Result<SeoSettings>> SetAsync(
        SeoSettingsRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Как изглежда дадена страница с текущите шаблони. `id` празно значи
    /// „вземи първия подходящ запис“ — екранът се отваря, без да е избрано
    /// нищо.
    /// </summary>
    Task<Result<SeoPreview>> PreviewAsync(
        SeoPageKind kind,
        Guid? id,
        CancellationToken cancellationToken = default);
}
