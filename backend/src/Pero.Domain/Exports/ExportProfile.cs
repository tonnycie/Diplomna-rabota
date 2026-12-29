using Pero.Domain.Common;

namespace Pero.Domain.Exports;

/// <summary>
/// Запазен профил на експорт (`10-baza-danni.md`): веднъж нагласени колони,
/// преименувания и филтри, които се зареждат със едно щракване — „фийд за
/// счетоводството“, „пренос към WooCommerce“.
///
/// Колоните и филтрите са JSON, не отделни таблици: четат се и се пишат само
/// целите, никога по една, и формата им е на говорещия с панела слой
/// (Pero.Application.Exports). Същото решение като Mapping в ImportRun по-късно.
/// </summary>
public class ExportProfile : BaseEntity, IAuditable
{
    public const string AuditType = "export_profile";

    public const int NameMaxLength = 128;

    public string Name { get; set; } = string.Empty;

    /// <summary>Кой речник от колони зарежда профилът (наш / WooCommerce).</summary>
    public ExportTemplate Template { get; set; }

    /// <summary>Файловият формат: Excel CSV / машинен CSV / TSV / XLSX.</summary>
    public ExportFileFormat Format { get; set; }

    /// <summary>
    /// Избраните колони КАТО ПОДРЕДЕН СПИСЪК: ключ, име във файла (Product_ID →
    /// ID), включена ли е. Пази и реда, и преименуванията.
    /// </summary>
    public string ColumnsJson { get; set; } = "[]";

    /// <summary>Филтрите: категории, видове, статус, вкл./изкл. изчерпани.</summary>
    public string FiltersJson { get; set; } = "{}";

    /// <summary>Дали мета/SEO колоните влизат.</summary>
    public bool IncludeMeta { get; set; }

    public string AuditEntityType => AuditType;
}
