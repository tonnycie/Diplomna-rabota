namespace Pero.Application.Seo;

/// <summary>
/// Един ред от списъка с пренасочвания. `Manual` идва от причината: екранът
/// различава „магазинът го направи, когато смених slug-а“ от „човек го въведе
/// на ръка“, защото второто не бива да се изтрива при чистене.
/// </summary>
public record RedirectItem(
    Guid Id,
    string FromPath,
    string ToPath,
    int StatusCode,
    string Reason,
    bool Manual,
    DateTimeOffset CreatedAt);

public class RedirectQuery
{
    /// <summary>Търси в двата адреса наведнъж: човекът помни единия от тях.</summary>
    public string? Search { get; set; }

    /// <summary>Само ръчните, само автоматичните, или всички при празно.</summary>
    public bool? Manual { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 25;
}

/// <summary>
/// Ръчно пренасочване. Кодът е 301 по подразбиране: пренесен сайт идва със
/// стари адреси, които няма да се върнат. 302 остава възможен за временните
/// случаи — кампания, която ще свърши.
/// </summary>
public record RedirectCreateRequest(string FromPath, string ToPath, int? StatusCode);
