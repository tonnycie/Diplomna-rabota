using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Media;
using Pero.Infrastructure.Files;

namespace Pero.Infrastructure.Media;

/// <summary>
/// Хранилището на медията върху файловата система. Единствената реализация за
/// този етап; облачната, ако дойде, подменя само този клас.
///
/// Приема само пътища от `MediaPaths`, затова не може да отвори документ на
/// клиент дори по погрешка (Р182).
/// </summary>
public class FileMediaStorage : FolderFileStorage, IMediaStorage
{
    public FileMediaStorage(
        IOptions<MediaStorageOptions> nastroyki,
        ILogger<FileMediaStorage> logger)
        : base(nastroyki.Value.Root, MediaPaths.IsSafe, logger)
    {
    }
}
