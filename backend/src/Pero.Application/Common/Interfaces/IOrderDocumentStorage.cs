namespace Pero.Application.Common.Interfaces;

/// <summary>
/// Хранилището на документите към поръчките: товарителници и фактури.
///
/// Действията са същите като в `IMediaStorage`, но интерфейсът е отделен
/// нарочно (решение Р182). С общ интерфейс разликата между двете папки би била
/// само в това коя реализация е подадена, а една грешка в регистрацията би
/// пуснала товарителница с име, телефон и адрес през публичния `/media/{id}`.
///
/// Засега го викат само тестовете. Ще го ползва задачата за товарителницата.
///
/// Пътищата са относителни и винаги минават през `OrderDocumentPaths`.
/// </summary>
public interface IOrderDocumentStorage
{
    Task SaveAsync(string relativePath, Stream content, CancellationToken cancellationToken = default);

    Stream OpenRead(string relativePath);

    bool Exists(string relativePath);

    /// <summary>Изтрива файла, ако го има. Липсващ файл не е грешка.</summary>
    void Delete(string relativePath);
}
