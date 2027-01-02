namespace Pero.Application.Stock;

/// <param name="Speshnost">
/// Колко дълбоко е под прага си: нула и по-малко значи изчерпано. Смята се на
/// сървъра, за да подрежда еднакво писмото и екрана — два преписа на една
/// подредба се разминават при първото равенство.
/// </param>
/// <param name="Stock">За продажба. Нула без следене: старото число не излиза (Р207).</param>
/// <param name="Izcherpan">Не може да се купи, било по число, било по статус.</param>
/// <param name="Reserved">Запазени в поръчки, които още не са изпратени (Р205). `null` без следене.</param>
/// <param name="OnShelf">За продажба плюс запазените. `null` без следене.</param>
/// <param name="StockStatus">Решава само без следене: `InStock` или `OutOfStock`.</param>
public record StockRow(
    Guid ProductVariantId,
    Guid ProductId,
    string ProductName,
    string ProductSlug,
    string? VariantLabel,
    string? Sku,
    int Stock,
    int? LowStockThreshold,
    bool IsActive,
    bool PodPraga,
    bool Izcherpan,
    double Speshnost,
    int? Reserved,
    int? OnShelf,
    bool TrackStock,
    string StockStatus,

    // Доставната цена за брой без ДДС (Р327). „Склад“ е с политика `Orders`
    // (Р330). НАЙ-ОТЗАД, с подразбиране — записът се чете по позиция.
    decimal? CostPrice = null);

/// <summary>Доставната цена на един вариант — редът „Доставна цена“ в „Инвентар“.</summary>
public record StockCostView(Guid ProductVariantId, decimal? CostPrice);

/// <param name="CostPrice">Над 0, до 1 000 000, до две цифри; празното я чисти.</param>
public record SetStockCostRequest(decimal? CostPrice);

public record StockPage(
    IReadOnlyList<StockRow> Items,
    int Total,
    int Page,
    int PageSize);

/// <param name="Kind">Един от `StockMovementKind`.</param>
/// <param name="Quantity">Промяната СЪС ЗНАК, както е в книгата.</param>
public record StockMovementView(
    Guid Id,
    string Kind,
    int Quantity,
    int StockAfter,
    string? Reason,
    Guid? OrderId,
    string? OrderNumber,
    string? UserEmail,
    DateTimeOffset CreatedAt,

    // Само при получена стока (Р209). Цената е за брой, без ДДС.
    decimal? UnitCost,
    string? SupplierName);

/// <param name="NewStock">
/// Преброеното НА РАФТА, не промяната и не числото за продажба (Р205). Името е
/// старо и остава, за да не се сменя договорът: без запазени бройки двете са
/// едно и също.
/// </param>
/// <param name="Reason">Задължителна — корекция без причина е загадка след месец.</param>
/// <param name="SeenOnShelf">
/// Рафтът, който е стоял на екрана, когато човекът е започнал да брои. `null`
/// значи „не сверявай“.
/// </param>
public record AdjustStockRequest(int NewStock, string Reason, int? SeenOnShelf = null);

/// <summary>
/// Отписването е отделен вид, защото отговаря на друг въпрос: корекцията казва
/// „сбъркали сме броенето“, отписването — „стоката я няма“.
/// </summary>
public record WriteOffStockRequest(int Quantity, string Reason);

/// <param name="Quantity">Колко са дошли. ДОБАВЯТ се, не са новото число.</param>
/// <param name="UnitCost">Доставната цена за брой, в евро, без ДДС.</param>
/// <param name="NewSupplierName">
/// Създава доставчика заедно с доставката. Ако вече го има, с каквито и да е
/// букви, се ползва записаният.
/// </param>
public record ReceiveStockRequest(
    int Quantity,
    decimal? UnitCost = null,
    Guid? SupplierId = null,
    string? NewSupplierName = null,
    string? Note = null);

public record SupplierItem(Guid Id, string Name);

/// <param name="Prag">Прагът на варианта — за да се види защо редът е в писмото.</param>
public record LowStockRow(
    string ProductName,
    string? VariantLabel,
    string? Sku,
    int Nalichnost,
    int? Prag);
