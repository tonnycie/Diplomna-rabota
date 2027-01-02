using Pero.Application.Common.Models;

namespace Pero.Application.Stock;

/// <param name="Tarsene">Търси в името на продукта и в артикулния номер.</param>
/// <param name="SamoPodPraga">Само вариантите под прага си.</param>
/// <param name="SamoIzcherpani">Само тези с нула бройки.</param>
public record StockFilters(
    string? Tarsene = null,
    bool SamoPodPraga = false,
    bool SamoIzcherpani = false,
    int Page = 1,
    int PageSize = 50,
    bool BezDostavnaCena = false);

public interface IStockService
{
    Task<StockPage> ListAsync(StockFilters filtri, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StockMovementView>> MovementsAsync(
        Guid productVariantId,
        CancellationToken cancellationToken = default);

    /// <summary>Корекция: подава се преброеното на рафта (Р205).</summary>
    Task<Result<StockRow>> AdjustAsync(
        Guid productVariantId,
        AdjustStockRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Отписване: подава се колко бройки изчезват.</summary>
    Task<Result<StockRow>> WriteOffAsync(
        Guid productVariantId,
        WriteOffStockRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Получена стока (Р209): добавя бройките, пази цената и доставчика в
    /// движението и изчиства „Очаква се на“.
    /// </summary>
    Task<Result<StockRow>> ReceiveAsync(
        Guid productVariantId,
        ReceiveStockRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Доставчиците, по азбучен ред.</summary>
    Task<IReadOnlyList<SupplierItem>> SuppliersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Вариантите под прага, подредени по спешност — за писмото и за таблото.
    /// </summary>
    Task<IReadOnlyList<LowStockRow>> LowStockAsync(CancellationToken cancellationToken = default);

    Task<Result<StockCostView>> CostAsync(Guid productVariantId, CancellationToken cancellationToken = default);

    Task<Result<StockCostView>> SetCostAsync(
        Guid productVariantId,
        SetStockCostRequest request,
        CancellationToken cancellationToken = default);
}
