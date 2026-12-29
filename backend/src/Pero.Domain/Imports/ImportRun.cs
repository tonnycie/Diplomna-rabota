using Pero.Domain.Common;

namespace Pero.Domain.Imports;

/// <summary>Откъде е файлът — решава речника на колоните и правилата на четене.</summary>
public enum ImportSource
{
    /// <summary>Нашият собствен експорт („наш формат“).</summary>
    Nash,

    /// <summary>WooCommerce CSV (`01-woocommerce-csv.md`).</summary>
    WooCommerce,

    /// <summary>Magento 2 CSV, simple + configurable (`05-magento.md`).</summary>
    Magento,
}

/// <summary>Състоянието на един импорт.</summary>
public enum ImportRunStatus
{
    /// <summary>Файлът е качен и разпознат; още нищо не е писано.</summary>
    Uploaded,

    /// <summary>Фоновата задача върви; прогресът е в броячите.</summary>
    Running,

    /// <summary>Приключил. Грешки по редове може да има — те са в отчета.</summary>
    Done,

    /// <summary>Паднал преди края: нещо извън отделните редове се счупи.</summary>
    Failed,

    /// <summary>Спрян от човек между два продукта.</summary>
    Cancelled,
}

/// <summary>
/// Журналът на импортите (`10-baza-danni.md`): кой файл, кога, от кого, какво
/// стана. Редът се създава при качването и живее през съпоставянето, прегледа
/// и самото изпълнение — затова има и състояние „качен“.
///
/// НЕ е IAuditable нарочно: прогресът се записва след всеки продукт и
/// автоматичният одит би направил по ред в дневника на всяко обновяване.
/// Изричният ред „product.imported“ се пише веднъж, в края.
/// </summary>
public class ImportRun : BaseEntity
{
    public const int FileNameMaxLength = 260;

    public ImportSource Source { get; set; }

    /// <summary>Името, с което човекът качи файла — само за показване.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>Къде лежи качен файлът (относителен път в хранилището на импорта).</summary>
    public string StoredPath { get; set; } = string.Empty;

    public ImportRunStatus Status { get; set; } = ImportRunStatus.Uploaded;

    public Guid? StartedByUserId { get; set; }

    public DateTimeOffset? StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    /// <summary>Валутата на файла: „EUR“ или „BGN“ (решение 9 — пита се при импорт).</summary>
    public string Currency { get; set; } = "EUR";

    /// <summary>Логическите редове с данни във файла.</summary>
    public int TotalRows { get; set; }

    /// <summary>Продуктите, които редовете образуват (вариациите се броят към своя продукт).</summary>
    public int TotalProducts { get; set; }

    public int Created { get; set; }

    public int Updated { get; set; }

    public int Skipped { get; set; }

    public int Errors { get; set; }

    /// <summary>Снимки, изтеглени в библиотеката (новите; завареният дубликат не се брои).</summary>
    public int ImagesDownloaded { get; set; }

    /// <summary>Провалени тегления на снимки. Провалът не спира реда (решение 7).</summary>
    public int ImagesFailed { get; set; }

    /// <summary>Как са били съпоставени колоните — за възпроизводимост на пуска.</summary>
    public string MappingJson { get; set; } = "[]";

    /// <summary>
    /// Отчетът извън броячите: създадените скрити категории/марки/тагове
    /// (решение 6 — собственикът ги преглежда и активира).
    /// </summary>
    public string? ReportJson { get; set; }

    public ICollection<ImportRunError> ErrorRows { get; set; } = new List<ImportRunError>();
}

/// <summary>
/// Ред от отчета на импорта: грешка или предупреждение по конкретен ред от
/// файла. Грешка значи „този продукт не влезе“; предупреждението казва какво
/// е пропуснато или създадено по пътя (провалена снимка, пропуснат grouped).
/// </summary>
public class ImportRunError : BaseEntity
{
    public const int RawRowMaxLength = 500;

    public const int MessageMaxLength = 1000;

    public Guid ImportRunId { get; set; }

    public ImportRun? ImportRun { get; set; }

    /// <summary>Физическият ред във файла, както го вижда текстов редактор.</summary>
    public int RowNumber { get; set; }

    /// <summary>Началото на суровия ред — колкото да се познае за кой запис става дума.</summary>
    public string RawRow { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    /// <summary>Предупреждение, не грешка: редът Е обработен.</summary>
    public bool Warning { get; set; }
}

/// <summary>Границите на импорта.</summary>
public static class ImportLimits
{
    /// <summary>
    /// Таванът на качения файл: 50 MB. Реалният експорт с 13 продукта е под
    /// 100 KB — 50 MB стигат за стотици хиляди редове, а всичко по-голямо е
    /// по-вероятно грешен файл, отколкото каталог.
    /// </summary>
    public const long MaxFileBytes = 50L * 1024 * 1024;

    /// <summary>Най-много записани редове-грешки на пуск — отчет, не журнал без край.</summary>
    public const int MaxErrorRows = 1000;

    /// <summary>Колко примерни реда връща прегледът (dry run).</summary>
    public const int PreviewRows = 20;
}
