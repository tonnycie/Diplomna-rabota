using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Pero.IntegrationTests.Infrastructure;

public sealed record PotrebitelTyalo(
    Guid Id,
    string Email,
    string? FirstName,
    string? LastName,
    string[] Roles);

public sealed record VhodTyalo(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    PotrebitelTyalo User);

public sealed record ProblemTyalo(
    string? Title,
    int? Status,
    string? Code,
    string? TraceId,
    Dictionary<string, string[]>? Errors);

public sealed record Sesiya(string AccessToken, string RefreshCookie, PotrebitelTyalo Potrebitel);

/// <summary>Отговорът на /api/auth/permissions.</summary>
public sealed record PermissionsTyalo(string[] Policies);

/// <summary>Ред от /api/audit.</summary>
public sealed record AuditRedTyalo(
    Guid Id,
    DateTimeOffset OccurredAt,
    Guid? UserId,
    string UserEmail,
    string Action,
    string? EntityType,
    string? EntityId,
    string? Changes,
    string? Ip);

/// <summary>Страница от /api/audit — формата на PagedResult&lt;T&gt;.</summary>
public sealed record AuditStranicaTyalo(
    AuditRedTyalo[] Items,
    int Page,
    int PageSize,
    int Total,
    int Pages);

/// <summary>Ред от /api/users.</summary>
public sealed record PotrebitelRedTyalo(
    Guid Id,
    string Email,
    string? FirstName,
    string? LastName,
    string FullName,
    string? Role,
    bool IsActive,
    bool HasPassword,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt);

public sealed record PotrebitelStranicaTyalo(
    PotrebitelRedTyalo[] Items,
    int Page,
    int PageSize,
    int Total,
    int Pages);

/// <summary>Отговорът на /api/users/{id} — редът плюс сесии и история.</summary>
public sealed record PotrebitelDetailTyalo(
    Guid Id,
    string Email,
    string? FirstName,
    string? LastName,
    string FullName,
    string? Role,
    bool IsActive,
    bool HasPassword,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt,
    int ActiveSessions,
    AuditRedTyalo[] RecentActivity);

/// <summary>Версия в отговора на библиотеката.</summary>
public sealed record MediaVersiyaTyalo(
    string Variant,
    int Width,
    int Height,
    string Format,
    long SizeBytes,
    string Url);

/// <summary>Отговорът на /api/media/{id} — целият запис със версиите.</summary>
public sealed record MediaDetailTyalo(
    Guid Id,
    string Kind,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    int Width,
    int Height,
    string Sha256,
    string? AltText,
    string? Title,
    string? ShortDescription,
    string? LongDescription,
    Guid? UploadedByUserId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    string Url,
    MediaVersiyaTyalo[] Renditions);

/// <summary>
/// Отговорът на качване. `AlreadyExisted` различава новия запис от върнатия
/// стар при дедупликация по хеш.
/// </summary>
public sealed record KachenoTyalo(MediaDetailTyalo Media, bool AlreadyExisted);

/// <summary>Ред от /api/media.</summary>
public sealed record MediaRedTyalo(
    Guid Id,
    string Kind,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    int Width,
    int Height,
    string? AltText,
    string? Title,
    DateTimeOffset CreatedAt,
    string Url,
    string? ThumbUrl);

public sealed record MediaStranicaTyalo(
    MediaRedTyalo[] Items,
    int Page,
    int PageSize,
    int Total,
    int Pages);

/// <summary>Възел от дървото в отговора на /api/categories.</summary>
public sealed record KategoriyaVazelTyalo(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Slug,
    int Depth,
    int SortOrder,
    bool IsActive,
    bool ShowInMenu,
    Guid? ImageMediaAssetId,
    KategoriyaVazelTyalo[] Children);

/// <summary>Звено от трохите.</summary>
public sealed record TrohaTyalo(Guid Id, string Name, string Slug);

/// <summary>Отговорът на /api/categories/{id}.</summary>
public sealed record KategoriyaDetailTyalo(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Slug,
    string Path,
    int Depth,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? ImageMediaAssetId,
    int SortOrder,
    bool IsActive,
    bool ShowInMenu,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    TrohaTyalo[] Breadcrumbs,
    KategoriyaVazelTyalo[] Children);

public static class TestoviPomoshtnitsi
{
    /// <summary>Влиза и връща токена заедно с refresh бисквитката.</summary>
    public static async Task<Sesiya> VlezAsync(
        this HttpClient klient,
        string imeyl,
        string parola = PeroApiFactory.Parola)
    {
        using var otgovor = await klient.PostAsJsonAsync(
            "/api/auth/login",
            new { email = imeyl, password = parola });

        otgovor.EnsureSuccessStatusCode();

        var tyalo = await otgovor.Content.ReadFromJsonAsync<VhodTyalo>()
            ?? throw new InvalidOperationException("Входът не върна тяло.");

        var biskvitka = otgovor.RefreshCookie()
            ?? throw new InvalidOperationException("Входът не върна refresh бисквитка.");

        return new Sesiya(tyalo.AccessToken, biskvitka, tyalo.User);
    }

    /// <summary>
    /// Стойността на refresh бисквитката от Set-Cookie. При изход и при отказан
    /// refresh сървърът праща същата бисквитка с празна стойност, за да я
    /// изтрие — затова празното се връща като null, а не като празен низ.
    /// </summary>
    public static string? RefreshCookie(this HttpResponseMessage otgovor)
    {
        if (!otgovor.Headers.TryGetValues("Set-Cookie", out var stoynosti))
        {
            return null;
        }

        var nachalo = PeroApiFactory.RefreshCookieIme + "=";

        var red = stoynosti.FirstOrDefault(
            stoynost => stoynost.StartsWith(nachalo, StringComparison.Ordinal));

        if (red is null)
        {
            return null;
        }

        var stoynostNaBiskvitkata = red.Split(';')[0][nachalo.Length..];

        return stoynostNaBiskvitkata.Length == 0 ? null : stoynostNaBiskvitkata;
    }

    public static async Task<ProblemTyalo?> ProblemAsync(this HttpResponseMessage otgovor) =>
        await otgovor.Content.ReadFromJsonAsync<ProblemTyalo>();

    /// <summary>Заявка с подадена refresh бисквитка и/или access токен.</summary>
    public static HttpRequestMessage Zayavka(
        HttpMethod metod,
        string pat,
        string? refreshCookie = null,
        string? accessToken = null)
    {
        var zayavka = new HttpRequestMessage(metod, pat);

        if (refreshCookie is not null)
        {
            zayavka.Headers.Add("Cookie", $"{PeroApiFactory.RefreshCookieIme}={refreshCookie}");
        }

        if (accessToken is not null)
        {
            zayavka.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return zayavka;
    }
}
