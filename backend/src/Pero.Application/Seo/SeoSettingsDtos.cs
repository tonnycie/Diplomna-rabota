using Pero.Domain.Seo;

namespace Pero.Application.Seo;

/// <summary>
/// Шаблоните за един вид страница, заедно с позволените променливи. Те идват
/// от сървъра, а не се повтарят в панела: екранът трябва да ги покаже на
/// човека, а два списъка биха се разминали при добавяне на нов вид страница.
/// </summary>
public record SeoTemplateItem(
    string Kind,
    string Title,
    string Description,
    IReadOnlyList<string> Variables,
    string TitleDefault,
    string DescriptionDefault);

/// <summary>Данните за разметката `WebSite` и за каноничните адреси.</summary>
public record SeoSiteInfo(
    string Name,
    string? AlternateName,
    string? Tagline,
    string? CanonicalOrigin);

/// <summary>
/// Данните за `Organization`/`OnlineStore`. Задължителни свойства Google не
/// иска — принципът е „колкото повече релевантни, толкова по-добре“.
/// </summary>
public record SeoOrganizationInfo(
    string? LegalName,
    string? VatId,
    Guid? LogoMediaAssetId,
    string? Email,
    string? Phone,
    string? StreetAddress,
    string? City,
    string? PostalCode,
    string? Country,
    IReadOnlyList<string> SameAs);

public record SeoSettings(
    IReadOnlyList<SeoTemplateItem> Templates,
    SeoSiteInfo Site,
    SeoOrganizationInfo Organization,
    string RobotsTxt,
    string RobotsDefault,
    bool IndexDrafts,
    bool IndexFiltered);

public record SeoTemplateInput(string Kind, string? Title, string? Description);

public record SeoSettingsRequest(
    IReadOnlyList<SeoTemplateInput> Templates,
    string? AlternateName,
    string? CanonicalOrigin,
    string? LegalName,
    string? VatId,
    Guid? LogoMediaAssetId,
    string? City,
    string? PostalCode,
    string? Country,
    IReadOnlyList<string>? SameAs,
    string? RobotsTxt,
    bool IndexDrafts,
    bool IndexFiltered,

    // Отметката за „Disallow: /“. Без нея записът се отказва: редът изключва
    // целия магазин от търсачките и никой не го пише нарочно, без да знае.
    bool ConfirmRobotsBlocksAll);

/// <summary>
/// Как ще изглежда страницата в резултатите. Служи на екрана за шаблоните:
/// редакторът вижда истински продукт, не „{{name}} — {{brand}}“.
/// </summary>
public record SeoPreview(
    string Kind,
    Guid? Id,
    string Name,
    string Path,
    string Title,
    string Description,
    bool TitleFromTemplate,
    bool DescriptionFromTemplate);
