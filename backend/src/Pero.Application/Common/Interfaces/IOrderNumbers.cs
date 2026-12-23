namespace Pero.Application.Common.Interfaces;

/// <summary>
/// Раздава следващия номер на поръчка (решение Р124).
///
/// Интерфейсът живее тук, РЕАЛИЗАЦИЯТА — в `Pero.Infrastructure`: единственият
/// верен начин минава през суров SQL с `OUTPUT`, а суровият SQL е знание за
/// базата, не за приложението. Същата граница като при `IPeroDbContext`.
///
/// `MAX(Number) + 1` не върши работа: две едновременни поръчки четат същия
/// максимум, преди едната да е записала реда си, а номерът е в уникален индекс
/// — значи втората пада точно когато магазинът има най-много клиенти.
/// </summary>
public interface IOrderNumbers
{
    /// <summary>Вдига брояча за годината и връща готовия номер.</summary>
    Task<string> SledvashtiyatAsync(int godina, CancellationToken cancellationToken = default);
}
