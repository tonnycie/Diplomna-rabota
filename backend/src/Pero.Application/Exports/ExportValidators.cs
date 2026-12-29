using FluentValidation;
using Pero.Domain.Catalog;
using Pero.Domain.Exports;

namespace Pero.Application.Exports;

/// <summary>
/// Общите правила на профила и на заявката за експорт: шаблон, формат,
/// колони, филтри. На едно място, защото са едни и същи данни по два пътя —
/// запазени в профил и подадени направо.
/// </summary>
internal static class ExportRules
{
    public static IRuleBuilderOptions<T, string> Shablon<T>(IRuleBuilder<T, string> pravilo) =>
        pravilo
            .NotEmpty().WithMessage("Шаблонът е задължителен.")
            .Must(shablon => Enum.TryParse<ExportTemplate>(shablon, ignoreCase: true, out _))
            .WithMessage("Непознат шаблон. Възможните са: "
                + string.Join(", ", Enum.GetNames<ExportTemplate>()));

    public static IRuleBuilderOptions<T, string> Format<T>(IRuleBuilder<T, string> pravilo) =>
        pravilo
            .NotEmpty().WithMessage("Форматът е задължителен.")
            .Must(format => Enum.TryParse<ExportFileFormat>(format, ignoreCase: true, out _))
            .WithMessage("Непознат формат. Възможните са: "
                + string.Join(", ", Enum.GetNames<ExportFileFormat>()));

    public static IRuleBuilderOptions<T, ExportColumnChoice> Kolona<T>(
        IRuleBuilder<T, ExportColumnChoice> pravilo) =>
        pravilo
            .Must(kolona => ExportColumns.Po(kolona.Key) is not null)
            .WithMessage((_, kolona) => $"Непозната колона: „{kolona.Key}“.")
            .Must(kolona => !kolona.Included || !string.IsNullOrWhiteSpace(kolona.FileName))
            .WithMessage((_, kolona) => $"Колоната „{kolona.Key}“ е без име във файла.")
            .Must(kolona => kolona.FileName is null || kolona.FileName.Length <= 200)
            .WithMessage((_, kolona) => $"Името на колоната „{kolona.Key}“ е до 200 знака.");

    /// <summary>
    /// „published“, „all“ или име на статус — но не кошчето: изтритото не е
    /// каталог и не се изнася.
    /// </summary>
    internal static bool StatusVreden(string status)
    {
        if (status.Equals("published", StringComparison.OrdinalIgnoreCase)
            || status.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return Enum.TryParse<ProductStatus>(status, ignoreCase: true, out var razpoznat)
            && razpoznat != ProductStatus.Trashed;
    }
}

public class ExportFiltersValidator : AbstractValidator<ExportFilters>
{
    public ExportFiltersValidator()
    {
        RuleFor(filtri => filtri.Status!)
            .Must(ExportRules.StatusVreden)
            .When(filtri => !string.IsNullOrEmpty(filtri.Status))
            .WithMessage("Непознат статус. Възможните са: published, all, "
                + string.Join(", ", Enum.GetNames<ProductStatus>()
                    .Where(ime => ime != nameof(ProductStatus.Trashed))));

        RuleForEach(filtri => filtri.Kinds)
            .Must(vid => Enum.TryParse<ProductKind>(vid, ignoreCase: true, out _))
            .When(filtri => filtri.Kinds is { Length: > 0 })
            .WithMessage("Непознат тип продукт. Възможните са: "
                + string.Join(", ", Enum.GetNames<ProductKind>()));
    }
}

public class ExportProfileSaveRequestValidator : AbstractValidator<ExportProfileSaveRequest>
{
    public ExportProfileSaveRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Името на профила е задължително.")
            .MaximumLength(ExportProfile.NameMaxLength)
            .WithMessage($"Името е до {ExportProfile.NameMaxLength} знака.");

        ExportRules.Shablon(RuleFor(request => request.Template));
        ExportRules.Format(RuleFor(request => request.Format));

        RuleFor(request => request.Columns)
            .NotEmpty().WithMessage("Профилът трябва да има поне една колона.");

        ExportRules.Kolona(RuleForEach(request => request.Columns));

        RuleFor(request => request.Filters!)
            .SetValidator(new ExportFiltersValidator())
            .When(request => request.Filters is not null);
    }
}

public class ExportRequestValidator : AbstractValidator<ExportRequest>
{
    public ExportRequestValidator()
    {
        // Или профил, или шаблон+формат — съвсем празна заявка няма какво да
        // генерира.
        RuleFor(request => request)
            .Must(request => request.ProfileId is not null
                || (!string.IsNullOrEmpty(request.Template) && !string.IsNullOrEmpty(request.Format)))
            .WithMessage("Подай профил или шаблон и формат.")
            .OverridePropertyName("profileId");

        ExportRules.Shablon(RuleFor(request => request.Template!))
            .When(request => !string.IsNullOrEmpty(request.Template));

        ExportRules.Format(RuleFor(request => request.Format!))
            .When(request => !string.IsNullOrEmpty(request.Format));

        ExportRules.Kolona(RuleForEach(request => request.Columns!))
            .When(request => request.Columns is { Length: > 0 });

        RuleFor(request => request.Filters!)
            .SetValidator(new ExportFiltersValidator())
            .When(request => request.Filters is not null);
    }
}
