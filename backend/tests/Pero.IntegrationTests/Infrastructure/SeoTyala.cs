namespace Pero.IntegrationTests.Infrastructure;

// Телата на отговорите от `api/seo`. Стоят в свой файл, а не в
// `TestoviPomoshtnitsi.cs`: онзи файл стигна 677 реда до края на Етап 5 и
// всяка следваща група записи го прави по-труден за четене, отколкото един
// файл на тема.

/// <summary>Шаблоните за един вид страница, заедно с позволените променливи.</summary>
public sealed record SeoShablonTyalo(
    string Kind,
    string Title,
    string Description,
    string[] Variables,
    string TitleDefault,
    string DescriptionDefault);

public sealed record SeoSaytTyalo(
    string Name,
    string? AlternateName,
    string? Tagline,
    string? CanonicalOrigin);

public sealed record SeoOrganizaciyaTyalo(
    string? LegalName,
    string? VatId,
    Guid? LogoMediaAssetId,
    string? Email,
    string? Phone,
    string? StreetAddress,
    string? City,
    string? PostalCode,
    string? Country,
    string[] SameAs);

public sealed record SeoNastroykiTyalo(
    SeoShablonTyalo[] Templates,
    SeoSaytTyalo Site,
    SeoOrganizaciyaTyalo Organization,
    string RobotsTxt,
    string RobotsDefault,
    bool IndexDrafts,
    bool IndexFiltered);

/// <summary>Как ще изглежда страницата в резултатите.</summary>
public sealed record SeoPregledTyalo(
    string Kind,
    Guid? Id,
    string Name,
    string Path,
    string Title,
    string Description,
    bool TitleFromTemplate,
    bool DescriptionFromTemplate);

/// <summary>Един ред от списъка с пренасочвания (Етап 6.5).</summary>
public sealed record PrenasochvaneTyalo(
    Guid Id,
    string FromPath,
    string ToPath,
    int StatusCode,
    string Reason,
    bool Manual,
    DateTimeOffset CreatedAt);

public sealed record PrenasochvaniyaStranicaTyalo(
    PrenasochvaneTyalo[] Items,
    int Page,
    int PageSize,
    int Total);
