using FluentValidation;

namespace Pero.Application.Reports;

/// <summary>
/// Телата на изтеглянията на „Поръчки“, „Вариации“, „Категории“ и „Кодове за
/// отстъпка“ (задача „Анализи → четири справки“, Етап 5): параметрите на
/// справката, подредбата, форматът и колоните — като при „Продукти“.
/// </summary>
public class OrderReportExportRequest
{
    public string? Preset { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? Compare { get; init; }

    public string? Show { get; init; }

    public string? Sort { get; init; }

    public bool Desc { get; init; } = true;

    public string? Format { get; init; }

    public List<string>? Columns { get; init; }
}

public class VariationReportExportRequest
{
    public string? Preset { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? Compare { get; init; }

    public List<Guid>? ProductIds { get; init; }

    public Guid? ModelOf { get; init; }

    public string? Q { get; init; }

    public string? Sort { get; init; }

    public bool Desc { get; init; } = true;

    public string? Format { get; init; }

    public List<string>? Columns { get; init; }
}

public class CategoryReportExportRequest
{
    public string? Preset { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? Compare { get; init; }

    public List<Guid>? CategoryIds { get; init; }

    public string? Q { get; init; }

    public string? Sort { get; init; }

    public bool Desc { get; init; } = true;

    public string? Format { get; init; }

    public List<string>? Columns { get; init; }
}

public class CouponReportExportRequest
{
    public string? Preset { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? Compare { get; init; }

    public List<string>? Keys { get; init; }

    public string? Q { get; init; }

    public string? Sort { get; init; }

    public bool Desc { get; init; } = true;

    public string? Format { get; init; }

    public List<string>? Columns { get; init; }
}

/// <summary>Дължината на търсенето — като в справките.</summary>
public class VariationReportExportRequestValidator : AbstractValidator<VariationReportExportRequest>
{
    public VariationReportExportRequestValidator() =>
        RuleFor(zayavka => zayavka.Q)
            .MaximumLength(ProductReportLimits.MaksTarsene)
            .WithMessage($"Търсенето е до {ProductReportLimits.MaksTarsene} знака.");
}

public class CategoryReportExportRequestValidator : AbstractValidator<CategoryReportExportRequest>
{
    public CategoryReportExportRequestValidator() =>
        RuleFor(zayavka => zayavka.Q)
            .MaximumLength(ProductReportLimits.MaksTarsene)
            .WithMessage($"Търсенето е до {ProductReportLimits.MaksTarsene} знака.");
}

public class CouponReportExportRequestValidator : AbstractValidator<CouponReportExportRequest>
{
    public CouponReportExportRequestValidator() =>
        RuleFor(zayavka => zayavka.Q)
            .MaximumLength(ProductReportLimits.MaksTarsene)
            .WithMessage($"Търсенето е до {ProductReportLimits.MaksTarsene} знака.");
}
