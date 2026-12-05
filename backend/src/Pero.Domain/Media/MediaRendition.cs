namespace Pero.Domain.Media;

/// <summary>
/// Една генерирана версия на качен файл. Нарочно НЕ наследява `BaseEntity`:
/// версия не се редактира, а се пресъздава от оригинала, значи `UpdatedAt`
/// няма какво да означава.
///
/// Отделна таблица, а не колони в `MediaAsset`, защото броят версии ще расте:
/// WebP и AVIF, единична и двойна плътност, а в Етап 18 — GLB и USDZ за AR.
/// Четири колони днес значат осем утре и осемнайсет накрая.
/// </summary>
public class MediaRendition
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid MediaAssetId { get; set; }

    public MediaAsset? Asset { get; set; }

    /// <summary>Едно от <see cref="MediaVariants"/>: thumb, card, gallery, zoom.</summary>
    public string Variant { get; set; } = string.Empty;

    public int Width { get; set; }

    public int Height { get; set; }

    /// <summary>`webp` или `jpeg` — втората остава за браузъри без WebP.</summary>
    public string Format { get; set; } = string.Empty;

    public string StoredPath { get; set; } = string.Empty;

    public long SizeBytes { get; set; }
}
