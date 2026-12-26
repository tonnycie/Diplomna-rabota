using Microsoft.Extensions.Logging;

namespace Pero.Infrastructure.Files;

/// <summary>
/// Общата работа с файлове в една папка: запис, четене, проверка, триене и
/// пазачът срещу излизане от нея.
///
/// Наследниците са тънки и казват само две неща: коя е папката и кой път е
/// техен (решение Р182). Кодът не се копира в тях, защото пазач на две места
/// се поправя само на едното.
/// </summary>
public abstract class FolderFileStorage
{
    private readonly string _koren;
    private readonly Func<string?, bool> _eValiden;
    private readonly ILogger _logger;

    /// <param name="root">
    /// Папката. Относителният път се смята спрямо работната папка на процеса.
    /// </param>
    /// <param name="isSafe">Дали относителният път е във формата на това хранилище.</param>
    protected FolderFileStorage(string root, Func<string?, bool> isSafe, ILogger logger)
    {
        _koren = root;
        _eValiden = isSafe;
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
        if (!_eValiden(otnositelen))
        {
            throw new ArgumentException(
                $"Пътят „{otnositelen}“ не е във формата на хранилището.",
                nameof(otnositelen));
        }

        var koren = Path.GetFullPath(_koren);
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
