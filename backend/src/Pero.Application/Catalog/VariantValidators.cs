using FluentValidation;

namespace Pero.Application.Catalog;

/// <summary>
/// Правилата за цената и промоцията. Общи за създаването и промяната, за да не
/// се разминат при първата поправка.
/// </summary>
public interface ICenaNaVariant
{
    decimal Price { get; }

    decimal? SalePrice { get; }

    DateTimeOffset? SaleStartsAt { get; }

    DateTimeOffset? SaleEndsAt { get; }

    int Stock { get; }

    string? Sku { get; }

    int? PackSize { get; }

    int? LowStockThreshold { get; }
}

internal static class VariantPravila
{
    internal static void Priloji<T>(AbstractValidator<T> validator)
        where T : ICenaNaVariant
    {
        validator.RuleFor(request => request.Sku).MaximumLength(64);

        validator.RuleFor(request => request.Price)
            .GreaterThanOrEqualTo(0m).WithMessage("Цената не може да е отрицателна.");

        validator.RuleFor(request => request.Stock)
            .GreaterThanOrEqualTo(0).WithMessage("Наличността не може да е отрицателна.");

        validator.RuleFor(request => request.PackSize)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Броят в опаковка започва от 1.")
            .When(request => request.PackSize != null);

        validator.RuleFor(request => request.LowStockThreshold)
            .GreaterThanOrEqualTo(0)
            .When(request => request.LowStockThreshold != null);

        // Промоционална цена, която не е по-ниска от редовната, не е
        // промоция — а зачертана цена над истинската е точно онова, което
        // Омнибус директивата забранява.
        validator.RuleFor(request => request.SalePrice)
            .GreaterThanOrEqualTo(0m)
            .LessThan(request => request.Price)
            .WithMessage("Промоционалната цена трябва да е по-ниска от редовната.")
            .When(request => request.SalePrice != null);

        // Край преди начало. Грешка по ПОЛЕ, не свой код: панелът може да
        // посочи самото поле, а кодът би стигнал само до общо съобщение.
        validator.RuleFor(request => request.SaleEndsAt)
            .GreaterThan(request => request.SaleStartsAt)
            .WithMessage("Краят на промоцията е преди началото ѝ.")
            .When(request => request.SaleStartsAt != null && request.SaleEndsAt != null);

        validator.RuleFor(request => request.SalePrice)
            .NotNull()
            .WithMessage("Период на промоция без промоционална цена не значи нищо.")
            .When(request => request.SaleStartsAt != null || request.SaleEndsAt != null);
    }
}

public class VariantCreateRequestValidator : AbstractValidator<VariantCreateRequest>
{
    public VariantCreateRequestValidator()
    {
        VariantPravila.Priloji(this);

        RuleForEach(request => request.Axes)
            .Must(os => os.AttributeId != Guid.Empty && os.AttributeValueId != Guid.Empty)
            .WithMessage("Празно ид в оста на варианта.");
    }
}

public class VariantUpdateRequestValidator : AbstractValidator<VariantUpdateRequest>
{
    public VariantUpdateRequestValidator()
    {
        VariantPravila.Priloji(this);

        RuleFor(request => request.SortOrder)
            .GreaterThanOrEqualTo(0)
            .When(request => request.SortOrder != null);

        RuleForEach(request => request.Axes)
            .Must(os => os.AttributeId != Guid.Empty && os.AttributeValueId != Guid.Empty)
            .WithMessage("Празно ид в оста на варианта.");
    }
}

public class VariantGenerateRequestValidator : AbstractValidator<VariantGenerateRequest>
{
    public VariantGenerateRequestValidator()
    {
        RuleFor(request => request.Axes)
            .NotEmpty().WithMessage("Матрицата иска поне една ос.");

        RuleForEach(request => request.Axes)
            .Must(os => os.AttributeId != Guid.Empty)
            .WithMessage("Празно ид на ос.");

        RuleFor(request => request.SkuPrefix).MaximumLength(32);

        RuleFor(request => request.Price)
            .GreaterThanOrEqualTo(0m)
            .When(request => request.Price != null);

        RuleFor(request => request.Stock)
            .GreaterThanOrEqualTo(0)
            .When(request => request.Stock != null);
    }
}

public class VariantReorderRequestValidator : AbstractValidator<VariantReorderRequest>
{
    public VariantReorderRequestValidator()
    {
        RuleFor(request => request.Ids)
            .NotEmpty().WithMessage("Подредбата иска списък с ид-та.");

        RuleForEach(request => request.Ids)
            .NotEqual(Guid.Empty).WithMessage("Празно ид в подредбата.");
    }
}
