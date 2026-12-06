namespace Pero.Application.Common.Interfaces;

/// <summary>
/// Хранилището на самите файлове. Отделено от базата, защото двете се менят
/// по различни причини: записът в базата си стои, когато файловете отидат в
/// облак, а файлът си стои, когато таблицата получи нова колона.
///
/// Пътищата са относителни и винаги минават през `MediaPaths` — реализацията
/// отказва всичко извън формата на хранилището.
/// </summary>
public interface IMediaStorage
{
    Task SaveAsync(string relativePath, Stream content, CancellationToken cancellationToken = default);

    /// <summary>
    /// Отваря файла за четене. Извиква се от отдаването, затова потокът не се
    /// буферира в паметта — снимка от петнайсет мегабайта на всяка заявка би
    /// била петнайсет мегабайта в паметта на процеса.
    /// </summary>
    Stream OpenRead(string relativePath);

    bool Exists(string relativePath);

    /// <summary>
    /// Изтрива файла, ако го има. Липсващ файл не е грешка: редът в базата и
    /// файлът на диска могат да се разминат, а изтриване, което пада заради
    /// вече липсващ файл, прави записа неизтриваем.
    /// </summary>
    void Delete(string relativePath);
}
