using Pero.Application.Common.Models;

namespace Pero.Application.Imports;

/// <summary>
/// Хранилището на качените импортни файлове. Отделно от медията и документите
/// по същата причина като тях (Р182): качен CSV няма работа зад публичния
/// `/media/{id}`.
/// </summary>
public interface IImportFileStorage
{
    Task SaveAsync(string relativePath, Stream content, CancellationToken cancellationToken = default);

    Stream OpenRead(string relativePath);

    bool Exists(string relativePath);

    void Delete(string relativePath);
}

/// <summary>Изтеглен файл по адрес: байтовете и името от адреса.</summary>
public sealed record DownloadedFile(byte[] Bytes, string FileName);

/// <summary>
/// Тегли снимка по адрес от импортния файл (решение 7: снимките се изтеглят
/// и се съхраняват при нас, никакъв hotlink). Интерфейс, за да може тестът да
/// подаде снимки без мрежа.
/// </summary>
public interface IImportImageDownloader
{
    /// <summary>Неуспехът е резултат, не изключение: провалено тегление не спира реда.</summary>
    Task<Result<DownloadedFile>> DownloadAsync(string url, CancellationToken cancellationToken = default);
}

/// <summary>
/// Опашката на фоновите импорти. В производство това е Hangfire; в тестовете —
/// нищо (тестът вика изпълнителя направо, както при насроченото публикуване).
/// </summary>
public interface IImportQueue
{
    void Pusni(Guid runId);
}
