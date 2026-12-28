using FluentValidation;
using Pero.Domain.Catalog;

namespace Pero.Application.Catalog;

/// <summary>
/// Границите преди заявката да стигне услугата (част В от договора).
/// Същите правила живеят и в услугата (`BundleService.OtkazAsync`), и в
/// базата (двете `CK_`) — тук са, за да станат грешка ПО ПОЛЕ, която
/// формата показва под самото поле.
/// </summary>
public class BundleInputValidator : AbstractValidator<BundleInput>
{
    public BundleInputValidator()
    {
        RuleFor(request => request.Title)
            .Must(zaglavie => !string.IsNullOrWhiteSpace(zaglavie)
                && zaglavie.Trim().Length <= 200)
            .WithMessage("Напиши заглавие до 200 знака.");

        RuleFor(request => request.Status)
            .Must(sastoyanie => BundleStatus.Vsichki.Contains(sastoyanie, StringComparer.Ordinal))
            .WithMessage("Състоянието е чернова или публикуван.");

        RuleFor(request => request.PrimaryDiscountPercent)
            .Must(BundleRules.ValidenProcent)
            .WithMessage("Намалението е цяло число, процент от 0 до 100.");

        RuleFor(request => request.Items).NotNull();

        // `ChildRules`, не `Must` върху реда: така грешката носи пътя до
        // самото поле („Items[2].DiscountPercent“) и формата я слага под
        // точното намаление, не под целия списък.
        RuleForEach(request => request.Items).ChildRules(red =>
        {
            red.RuleFor(item => item.ProductId)
                .NotEqual(Guid.Empty)
                .WithMessage("Празно ид на продукт.");

            red.RuleFor(item => item.DiscountPercent)
                .Must(BundleRules.ValidenProcent)
                .WithMessage("Намалението е цяло число, процент от 0 до 100.");
        });

        RuleFor(request => request.Items)
            .Must(redove => redove == null || redove
                .Select(red => red.ProductId)
                .Distinct()
                .Count() == redove.Count)
            .WithMessage("Един и същ продукт е посочен два пъти.");

        RuleFor(request => request.Items)
            .Must(redove => redove == null || BundleRules.VPredelaNaSastava(redove.Count))
            .WithMessage($"До {CatalogLimits.ProduktiVBandal} продукта в бъндъл.");
    }
}

public class BundleQueryValidator : AbstractValidator<BundleQuery>
{
    public BundleQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThan(0).WithMessage("Страницата започва от 1.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, CatalogLimits.RedoveNaStranicaVPanela)
            .WithMessage($"Размерът на страницата е между 1 и {CatalogLimits.RedoveNaStranicaVPanela}.");

        RuleFor(query => query.Search)
            .MaximumLength(256).WithMessage("Търсенето е твърде дълго.");

        // Непознатото се отказва, не се подменя тихо с подразбирането —
        // същото съображение като при марките.
        RuleFor(query => query.Sort!)
            .Must(pole => BundleSortFields.All.Contains(pole, StringComparer.Ordinal))
            .When(query => !string.IsNullOrWhiteSpace(query.Sort))
            .WithMessage("Непознато поле за подредба: " + string.Join(", ", BundleSortFields.All));

        RuleFor(query => query.Status!)
            .Must(sastoyanie => BundleStatus.Vsichki.Contains(sastoyanie, StringComparer.Ordinal))
            .When(query => !string.IsNullOrWhiteSpace(query.Status))
            .WithMessage("Непознато състояние: чернова или публикуван.");
    }
}

public class ProductBundlesRequestValidator : AbstractValidator<ProductBundlesRequest>
{
    public ProductBundlesRequestValidator()
    {
        RuleFor(request => request.BundleIds)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(idta => !idta.Contains(Guid.Empty)).WithMessage("Празно ид в списъка.")
            .Must(idta => idta.Distinct().Count() == idta.Count)
            .WithMessage("Един и същ бъндъл е посочен два пъти.");
    }
}
