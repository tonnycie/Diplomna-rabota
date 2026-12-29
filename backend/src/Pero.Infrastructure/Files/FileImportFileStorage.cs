using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pero.Application.Imports;
using Pero.Domain.Imports;

namespace Pero.Infrastructure.Files;

public class ImportStorageOptions
{
    public const string SectionName = "Imports";

    /// <summary>
    /// Папката на качените импортни файлове. Отделна от снимките и документите
    /// (Р182): качен CSV няма работа зад публичния `/media/{id}`.
    /// </summary>
    public string Root { get; set; } = "storage/imports";
}

/// <summary>
/// Хранилището на качените импортни файлове: `<ид на пуска>.csv` в своя папка.
/// Файлът живее от качването до пускането — прегледът и фоновата задача го
/// четат оттук.
/// </summary>
public class FileImportFileStorage : FolderFileStorage, IImportFileStorage
{
    public FileImportFileStorage(
        IOptions<ImportStorageOptions> nastroyki,
        ILogger<FileImportFileStorage> logger)
        : base(nastroyki.Value.Root, ImportFilePaths.IsSafe, logger)
    {
    }
}
