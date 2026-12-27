using FluentValidation;
using Pero.Domain.Stock;

namespace Pero.Application.Stock;

/// <summary>
/// Заявките към склада. Без тях причина над 500 знака падаше чак в базата, като
/// 500 вместо отказ по поле.
///
/// Липсващата причина нарочно не е тук: тя си има код (`stock.reason_required`),
/// по който панелът я познава.
/// </summary>
public class AdjustStockRequestValidator : AbstractValidator<AdjustStockRequest>
{
    public AdjustStockRequestValidator()
    {
        RuleFor(request => request.NewStock)
            .Must(StockLimits.VernoKolichestvo)
            .WithMessage(StockLimits.KolichestvoSaobshtenie);

        RuleFor(request => request.Reason).DoTekstaNaKnigata();
    }
}

public class WriteOffStockRequestValidator : AbstractValidator<WriteOffStockRequest>
{
    public WriteOffStockRequestValidator()
    {
        RuleFor(request => request.Reason).DoTekstaNaKnigata();
    }
}

public class ReceiveStockRequestValidator : AbstractValidator<ReceiveStockRequest>
{
    /// <summary>
    /// Не е в договора: над него числото не се побира в колоната и заявката би
    /// паднала с 500.
    /// </summary>
    private const decimal CenaDo = 1_000_000m;

    public ReceiveStockRequestValidator()
    {
        RuleFor(request => request.Quantity)
            .InclusiveBetween(1, StockLimits.DostavkaDo)
            .WithMessage(StockLimits.DostavkaSaobshtenie);

        RuleFor(request => request.UnitCost)
            .Cascade(CascadeMode.Stop)
            .Must(cena => cena is not { } suma || (suma > 0m && decimal.Round(suma, 2) == suma))
            .WithMessage("Цената е по-голяма от нула, с най-много две цифри след запетаята.")
            .Must(cena => cena is null or <= CenaDo)
            .WithMessage("Провери цената.");

        RuleFor(request => request.SupplierId)
            .Must((request, dostavchik) => dostavchik is null
                || string.IsNullOrWhiteSpace(request.NewSupplierName))
            .WithMessage("Избери доставчик или напиши нов, не и двете.");

        RuleFor(request => request.NewSupplierName)
            .Must(ime => (ime?.Trim().Length ?? 0) <= Supplier.NameMaxLength)
            .WithMessage($"Името е до {Supplier.NameMaxLength} знака.");

        RuleFor(request => request.Note).DoTekstaNaKnigata();
    }
}

internal static class StockTextRules
{
    /// <summary>Мери се каквото ще се запише: без интервалите отпред и отзад.</summary>
    public static IRuleBuilderOptions<T, string?> DoTekstaNaKnigata<T>(
        this IRuleBuilder<T, string?> pravilo) =>
        pravilo
            .Must(tekst => (tekst?.Trim().Length ?? 0) <= StockLimits.TekstDo)
            .WithMessage(StockLimits.TekstSaobshtenie);
}
