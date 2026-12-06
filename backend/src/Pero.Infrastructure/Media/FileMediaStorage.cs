using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Media;

namespace Pero.Infrastructure.Media;

/// <summary>
/// Хранилище върху файловата система. Единствената реализация за този етап;
/// облачната, ако дойде, подменя само този клас.
/// </summary>
public class FileMediaStorage : IMediaStorage
{
    private readonly MediaStorageOptions _nastroyki;
    private readonly ILogger<FileMediaStorage> _logger;

    public FileMediaStorage(
        IOptions<MediaStorageOptions> nastroyki,
        ILogger<FileMediaStorage> logger)
    {
        _nastroyki = nastroyki.Value;
        _logger = logger;
    }

    public async Task SaveAsync(
        string relativePath,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        var pat = Palen(relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(pat)!);

        // FileShare.None, докато пишем: половин файл, прочетен от отдаването,
        // е по-лош от липсващ файл — браузърът кешира счупеното изображение.
        await using var fayl = new FileStream(
            pat,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None);

        await content.CopyToAsync(fayl, cancellationToken);
    }

    public Stream OpenRead(string relativePath) =>
        new FileStream(
            Palen(relativePath),
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            useAsync: true);

    public bool Exists(string relativePath) => File.Exists(Palen(relativePath));

    public void Delete(string relativePath)
    {
        var pat = Palen(relativePath);

        if (!File.Exists(pat))
        {
            // Редът в базата и файлът на диска могат да се разминат — например
            // ако някой е чистил папката на ръка. Изтриване, което пада
            // заради това, прави записа неизтриваем.
            _logger.LogWarning("Файлът „{Pat}“ вече не съществува при изтриване.", relativePath);

            return;
        }

        File.Delete(pat);
    }

    private string Palen(string otnositelen)
    {
        if (!MediaPaths.IsSafe(otnositelen))
        {
            throw new ArgumentException(
                $"Пътят „{otnositelen}“ не е във формата на хранилището.",
                nameof(otnositelen));
        }

        var koren = Path.GetFullPath(_nastroyki.Root);
        var palen = Path.GetFullPath(Path.Combine(koren, otnositelen));

        // Разделителят в края не е дребнаво: без него корен „D:\media“ би
        // приел и „D:\media-drugo\...“, защото низът наистина започва с него.
        var korenSRazdelitel = koren.EndsWith(Path.DirectorySeparatorChar)
            ? koren
            : koren + Path.DirectorySeparatorChar;

        // Защита в дълбочина. Шаблонът горе вече е отказал всичко подозрително,
        // но проверката е евтина, а последствието от пропуск е четене на
        // произволен файл от диска на сървъра.
        if (!palen.StartsWith(korenSRazdelitel, StringComparison.Ordinal))
        {
            throw new ArgumentException("Пътят извежда извън хранилището.", nameof(otnositelen));
        }

        return palen;
    }
}
