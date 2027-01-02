using FluentValidation;

namespace Pero.Application.Reports;

/// <summary>Заявка на справка със страници — за общата проверка.</summary>
public interface IReportPageQuery
{
    int Page { get; }

    int PageSize { get; }
}

/// <summary>Заявка на справка със страници и търсене.</summary>
public interface IReportSearchQuery : IReportPageQuery
{
    string? Q { get; }
}

/// <summary>
/// Само страницата (и при търсене — дължината му), по образеца на
/// `ProductQueryValidator`. Периодът, сравнението, подредбата и броят избрани
/// се проверяват в услугата: техните кодове `report.…` иначе биха станали
/// общия `validation_failed`.
/// </summary>
public abstract class ReportPageQueryValidator<T> : AbstractValidator<T>
    where T : IReportPageQuery
{
    protected ReportPageQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThanOrEqualTo(1).WithMessage("Страницата започва от 1.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, ProductReportLimits.MaksRedoveNaStranica)
            .WithMessage($"Големината на страницата е между 1 и {ProductReportLimits.MaksRedoveNaStranica}.");
    }
}

/// <summary>Страницата и дължината на търсенето.</summary>
public abstract class ReportSearchQueryValidator<T> : ReportPageQueryValidator<T>
    where T : IReportSearchQuery
{
    protected ReportSearchQueryValidator()
    {
        RuleFor(query => query.Q)
            .MaximumLength(ProductReportLimits.MaksTarsene)
            .WithMessage($"Търсенето е до {ProductReportLimits.MaksTarsene} знака.");
    }
}

public class ProductReportQueryValidator : ReportSearchQueryValidator<ProductReportQuery>;

/// <summary>„Поръчки“ е без търсене.</summary>
public class OrderReportQueryValidator : ReportPageQueryValidator<OrderReportQuery>;

public class VariationReportQueryValidator : ReportSearchQueryValidator<VariationReportQuery>;

public class CategoryReportQueryValidator : ReportSearchQueryValidator<CategoryReportQuery>;

public class CouponReportQueryValidator : ReportSearchQueryValidator<CouponReportQuery>;
