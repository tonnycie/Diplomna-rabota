using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pero.Application.Feeds;
using Pero.Domain.Feeds;

namespace Pero.Infrastructure.Files;

public class FeedStorageOptions
{
    public const string SectionName = "Feeds";

    /// <summary>Папката на генерираните фидове — отделна, както при импорта.</summary>
    public string Root { get; set; } = "storage/feeds";
}

/// <summary>
/// Хранилището на фид файловете. Пази ги <see cref="FolderFileStorage"/>, а
/// отгоре стои единственото специално: АТОМАРНАТА подмяна — пише се временен
/// файл и се премества върху стария с една операция на файловата система.
/// Паралелно теглене вижда или стария цял файл, или новия цял, никога половин.
/// </summary>
public class FileFeedStorage : FolderFileStorage, IFeedFileStorage
{
    private readonly string _koren;

    public FileFeedStorage(
        IOptions<FeedStorageOptions> nastroyki,
        ILogger<FileFeedStorage> logger)
        : base(nastroyki.Value.Root, FeedFilePaths.IsSafe, logger)
    {
        _koren = nastroyki.Value.Root;
    }

    public async Task SaveAtomicAsync(
        string relativePath,
        byte[] content,
        CancellationToken cancellationToken = default)
    {
        Proveri(relativePath);

        // Временното име е уникално: две едновременни генерирания на един фид
        // не си пишат в един и същ временен файл — последното преместване
        // печели, но и двата файла са цели.
        var vremenen = $"{relativePath}.tmp-{Guid.NewGuid():N}";

        using (var potok = new MemoryStream(content, writable: false))
        {
            await SaveAsync(vremenen, potok, cancellationToken);
        }

        var koren = Path.GetFullPath(_koren);
        var iztochnik = Path.Combine(koren, vremenen);
        var cel = Path.Combine(koren, relativePath);

        // File.Move с презапис е атомарен в рамките на един том — а коренът е
        // една папка, значи един том. Но при ЕДНОВРЕМЕННИ премествания върху
        // една цел Windows отказва губещия с „Access to the path is denied“,
        // докато печелившият държи целта (а антивирус може да я задържи и
        // след това). Няколко кратки опита: файлът е цял на диска и кой от
        // двата цели файла остане последен е без значение.
        for (var opit = 1; ; opit++)
        {
            try
            {
                File.Move(iztochnik, cel, overwrite: true);

                return;
            }
            catch (Exception izklyuchenie)
                when (opit < 5
                    && izklyuchenie is UnauthorizedAccessException or IOException)
            {
                await Task.Delay(20 * opit, cancellationToken);
            }
            catch
            {
                // Отказалият не оставя боклук: временният файл пада, целта —
                // старият цял файл — си стои, както обещава услугата.
                try
                {
                    File.Delete(iztochnik);
                }
                catch (Exception pochistvane)
                    when (pochistvane is UnauthorizedAccessException or IOException)
                {
                    // Грешката на преместването е по-важната: тя стига до
                    // човека, а осиротелият временен файл е само боклук.
                }

                throw;
            }
        }
    }

    public long Size(string relativePath)
    {
        Proveri(relativePath);

        var koren = Path.GetFullPath(_koren);

        return new FileInfo(Path.Combine(koren, relativePath)).Length;
    }

    /// <summary>Пазачът и тук: Move и FileInfo заобикалят основния клас.</summary>
    private static void Proveri(string relativePath)
    {
        if (!FeedFilePaths.IsSafe(relativePath))
        {
            throw new ArgumentException(
                $"Пътят „{relativePath}“ не е във формата на хранилището на фидове.",
                nameof(relativePath));
        }
    }
}
