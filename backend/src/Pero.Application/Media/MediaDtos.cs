using Pero.Domain.Media;

namespace Pero.Application.Media;

/// <summary>Ред в библиотеката — толкова, колкото трябва на решетката с плочки.</summary>
public record MediaListItem(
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

public record MediaRenditionItem(
    string Variant,
    int Width,
    int Height,
    string Format,
    long SizeBytes,
    string Url);

/// <summary>
/// Целият запис. `UploadedByName` е името на ПЪРВИЯ качил, а без име имейлът
/// му. Null значи, че човекът вече го няма: `UploadedByUserId` остава.
/// </summary>
public record MediaDetail(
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
    IReadOnlyList<MediaRenditionItem> Renditions,
    string? UploadedByName,
    string DownloadUrl);

/// <summary>
/// Файл за качване. Нарочно не е `IFormFile`: приложният слой не бива да
/// знае, че отсреща има HTTP — утре същото качване може да дойде от фонов
/// внос на каталог.
///
/// `Spin` значи кадър за 360° изглед: записът е същият ред в библиотеката,
/// но файловете му стоят в под-папката `360` (виж `MediaPaths.SpinPodKoren`).
/// НАЙ-ОТЗАД и със стойност по подразбиране: записите се четат по позиция.
/// </summary>
public record MediaUpload(string FileName, long Length, Stream Content, bool Spin = false);

/// <summary>
/// Резултатът от качване. `AlreadyExisted` казва, че файлът вече е бил в
/// библиотеката и е върнат същият запис (решение Р16) — без това панелът
/// показва „готово“, а в решетката няма нова плочка и човекът не разбира защо.
/// </summary>
public record MediaUploadResult(MediaDetail Media, bool AlreadyExisted);

/// <summary>
/// Файл, готов за отдаване. `ETag` и `LastModified` идват оттук, а не от
/// контролера: той не знае, че хешът е на целия запис и че две версии на един
/// запис имат едно и също SHA — с общ ETag браузърът би показал миниатюрата
/// там, където се иска голямата снимка.
///
/// `Kind` казва на контролера дали да прати и името: документът се отваря и се
/// запазва, а името на снимка никой не вижда.
///
/// `DownloadName` е за свалянето и може да се различава от `FileName`:
/// разширението му е на записания файл.
/// </summary>
public record MediaFile(
    MediaKind Kind,
    Stream Content,
    string ContentType,
    string FileName,
    string DownloadName,
    string ETag,
    DateTimeOffset LastModified);

public class MediaQuery
{
    /// <summary>Търси в името на файла, алт текста и заглавието.</summary>
    public string? Search { get; set; }

    public string? Kind { get; set; }

    /// <summary>
    /// Филтърът по дата (Р226): двете вървят само заедно — година без месец е
    /// половин въпрос и валидаторът я отказва. По `CreatedAt`, който е UTC,
    /// като папките на хранилището (Д40).
    /// </summary>
    public int? Year { get; set; }

    public int? Month { get; set; }

    public int Page { get; set; } = 1;

    /// <summary>Двайсет и четири се дели на 2, 3, 4 и 6 — всяка решетка излиза пълна.</summary>
    public int PageSize { get; set; } = 24;
}

/// <summary>Месец, в който има качени файлове (Р226): за филтъра по дата.</summary>
public record MediaMonth(int Year, int Month);

/// <summary>
/// Четирите SEO полета от Ф1.3. Само те се редактират: размерите, типът и
/// хешът идват от самия файл и промяната им би ги направила лъжа.
/// </summary>
public record MediaUpdateRequest(
    string? AltText,
    string? Title,
    string? ShortDescription,
    string? LongDescription);
