using Pero.Domain.Common;

namespace Pero.Domain.Feeds;

/// <summary>Видът на фида — решава имената и стойностите на диалекта.</summary>
public enum FeedKind
{
    /// <summary>Google Merchant Center (и Google Ads — един и същи фид).</summary>
    Google,

    /// <summary>Meta (Facebook/Instagram) каталог.</summary>
    Meta,

    /// <summary>TikTok каталог.</summary>
    TikTok,

    /// <summary>Общ XML — пълният пренос, без маркетинговите изисквания.</summary>
    GenericXml,
}

/// <summary>Файловият формат на фида: XML (RSS 2.0 с g:) или TSV.</summary>
public enum FeedFormat
{
    Xml,
    Tsv,
}

/// <summary>
/// Динамичен фид (`10-baza-danni.md`): ние генерираме файла по график и го
/// пазим; платформата тегли от публичен адрес с таен ключ. Генерирането не
/// става при заявка — fetch-ът на Google не бива да чака, а грешка при нас не
/// бива да му дава 500 (сервира се последният добър файл).
/// </summary>
public class Feed : BaseEntity, IAuditable
{
    public const string AuditType = "feed";

    public const int NameMaxLength = 128;

    public const int TokenMaxLength = 64;

    public FeedKind Kind { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Тайният ключ в адреса `/feeds/&lt;token&gt;`. Криптографски случаен
    /// (<see cref="FeedToken"/>); смяната му прави стария адрес 404.
    /// </summary>
    public string Token { get; set; } = string.Empty;

    public FeedFormat Format { get; set; }

    /// <summary>
    /// През колко минути се генерира файлът (решение 3: богат избор —
    /// <see cref="FeedIntervals"/>). Платформата може да тегли и по-рядко:
    /// тогава просто взима последния генериран.
    /// </summary>
    public int IntervalMinutes { get; set; } = FeedIntervals.PoPodrazbirane;

    /// <summary>Кои незадължителни полета влизат — JSON списък от ключове.</summary>
    public string ColumnsJson { get; set; } = "[]";

    /// <summary>Филтрите: категории, типове, изчерпаните (решение 11).</summary>
    public string FiltersJson { get; set; } = "{}";

    public bool IsActive { get; set; } = true;

    // --- Статистика на последното генериране ---------------------------------

    public DateTimeOffset? LastGeneratedAt { get; set; }

    public int LastProductCount { get; set; }

    /// <summary>Пропуснатите без снимка/цена (решение 12) — броячът за панела.</summary>
    public int LastSkippedCount { get; set; }

    /// <summary>Грешката на последния опит. Генерирането НЕ трие последния добър файл.</summary>
    public string? LastError { get; set; }

    /// <summary>Относителният път на последния генериран файл в хранилището на фидовете.</summary>
    public string? FilePath { get; set; }

    public ICollection<FeedFetchLog> FetchLogs { get; set; } = new List<FeedFetchLog>();

    public string AuditEntityType => AuditType;
}

/// <summary>
/// Ред за всяко теглене на фида: кога, от кого (User-Agent, IP), какво върна
/// сървърът и колко байта. Фонова чистка пази последните 90 дни.
/// </summary>
public class FeedFetchLog
{
    public const int UserAgentMaxLength = 256;

    public const int IpMaxLength = 64;

    /// <summary>Дните, след които логът се чисти.</summary>
    public const int RetentionDays = 90;

    public Guid Id { get; set; }

    public Guid FeedId { get; set; }

    public Feed? Feed { get; set; }

    public DateTimeOffset FetchedAt { get; set; }

    public string? UserAgent { get; set; }

    public string? IpAddress { get; set; }

    public int StatusCode { get; set; }

    public long Bytes { get; set; }
}

/// <summary>Интервалите на генериране (решение 3) и препоръката по размер.</summary>
public static class FeedIntervals
{
    /// <summary>30 мин / 1 ч / 3 ч / 6 ч / 12 ч / 24 ч / седмично.</summary>
    public static readonly int[] Pozvoleni = [30, 60, 180, 360, 720, 1440, 10080];

    public const int PoPodrazbirane = 1440;

    /// <summary>
    /// Разумният интервал според броя продукти (решение 3/15): малък фид може
    /// и често, голям фид на половин час гори машината за нищо — Google и
    /// без това тегли най-много веднъж на ден.
    /// </summary>
    public static int Preporachan(int broyProdukti) => broyProdukti switch
    {
        <= 500 => 30,
        <= 2000 => 60,
        <= 10000 => 180,
        _ => 360,
    };
}
