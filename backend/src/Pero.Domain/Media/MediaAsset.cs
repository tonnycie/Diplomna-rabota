using System.ComponentModel.DataAnnotations.Schema;
using Pero.Domain.Common;

namespace Pero.Domain.Media;

/// <summary>
/// Качен файл — оригиналът и всичко, което се знае за него. Генерираните
/// версии живеят отделно, в <see cref="MediaRendition"/>.
///
/// `IAuditable`, защото алт текстът и заглавието са съдържание: „кой смени
/// алт текста на главната снимка“ е въпрос, който се задава.
/// </summary>
public class MediaAsset : BaseEntity, IAuditable
{
    public const string AuditType = "media";

    public MediaKind Kind { get; set; } = MediaKind.Image;

    /// <summary>
    /// Името, с което файлът е дошъл. Пази се за показване в панела и за
    /// изтегляне. Пътят на диска никога не се сглобява от него — потребителско
    /// име на файл може да съдържа `..\` и да изведе записа извън папката.
    /// </summary>
    public string OriginalFileName { get; set; } = string.Empty;

    /// <summary>
    /// Относителният път в хранилището, например `2026/12/01932f4c….webp`.
    /// Относителен нарочно: преместването на хранилището или качването в облак
    /// не трябва да значи обхождане на таблицата.
    /// </summary>
    public string StoredPath { get; set; } = string.Empty;

    /// <summary>
    /// Типът, разпознат по съдържанието на файла, а не по разширението или по
    /// това, което браузърът е казал.
    /// </summary>
    public string ContentType { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    /// <summary>
    /// SHA-256 на съдържанието, шестнайсетично. Уникален индекс: качването на
    /// вече качен файл връща съществуващия запис, вместо да прави второ копие
    /// (решение Р16).
    /// </summary>
    public string Sha256 { get; set; } = string.Empty;

    /// <summary>
    /// Алт текст — какво се вижда на снимката, за екранен четец и за търсачка.
    /// Nullable в базата, но задължителен при публикуване на продукта:
    /// задължителен още при качването кара хората да пишат „снимка1“, само за
    /// да затворят формата.
    /// </summary>
    public string? AltText { get; set; }

    public string? Title { get; set; }

    public string? ShortDescription { get; set; }

    public string? LongDescription { get; set; }

    /// <summary>
    /// Кой я е качил. Без чужд ключ — записът трябва да преживее изтриването
    /// на потребителя, по същата причина като реда в дневника.
    /// </summary>
    public Guid? UploadedByUserId { get; set; }

    public ICollection<MediaRendition> Renditions { get; set; } = [];

    [NotMapped]
    public string AuditEntityType => AuditType;
}
