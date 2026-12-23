namespace Pero.Application.Stock;

/// <param name="Speshnost">
/// Колко дълбоко е под прага си: нула и по-малко значи изчерпано. Смята се на
/// сървъра, за да подрежда еднакво писмото и екрана — два преписа на една
/// подредба се разминават при първото равенство.
/// </param>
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
    double Speshnost);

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
    DateTimeOffset CreatedAt);

/// <param name="NewStock">
/// ЖЕЛАНАТА наличност, не промяната (Р144 и коментарът в
/// `StockMovementRules.SmetniKorekciya`): човек, който брои склада, знае колко
/// е преброил.
/// </param>
/// <param name="Reason">Задължителна — корекция без причина е загадка след месец.</param>
public record AdjustStockRequest(int NewStock, string Reason);

/// <param name="Kind">
/// `Adjustment` или `Writeoff`. Отписването е отделен вид, защото отговаря на
/// друг въпрос: корекцията казва „сбъркали сме броенето“, отписването —
/// „стоката я няма“.
/// </param>
public record WriteOffStockRequest(int Quantity, string Reason);

/// <param name="Prag">Прагът на варианта — за да се види защо редът е в писмото.</param>
public record LowStockRow(
    string ProductName,
    string? VariantLabel,
    string? Sku,
    int Nalichnost,
    int? Prag);
