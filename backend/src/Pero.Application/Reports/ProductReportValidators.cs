using FluentValidation;

namespace Pero.Application.Reports;

/// <summary>
/// Само страницата и дължината на търсенето, по образеца на
/// `ProductQueryValidator`. Периодът, сравнението, подредбата и броят продукти
/// се проверяват в услугата: техните кодове `report.…` иначе биха станали
/// общия `validation_failed`.
/// </summary>
public class ProductReportQueryValidator : AbstractValidator<ProductReportQuery>
{
    public ProductReportQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThanOrEqualTo(1).WithMessage("Страницата започва от 1.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, ProductReportLimits.MaksRedoveNaStranica)
            .WithMessage($"Големината на страницата е между 1 и {ProductReportLimits.MaksRedoveNaStranica}.");

        RuleFor(query => query.Q)
            .MaximumLength(ProductReportLimits.MaksTarsene)
            .WithMessage($"Търсенето е до {ProductReportLimits.MaksTarsene} знака.");
    }
}
