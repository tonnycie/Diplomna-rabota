using FluentValidation;
using Pero.Domain.Imports;

namespace Pero.Application.Imports;

/// <summary>
/// Настройките на прегледа и пускането: източник, валута, съпоставяне.
/// Валутата е изричният въпрос от решение 9 — EUR или BGN, нищо трето.
/// </summary>
public class ImportSettingsRequestValidator : AbstractValidator<ImportSettingsRequest>
{
    public ImportSettingsRequestValidator()
    {
        RuleFor(request => request.Source!)
            .Must(source => Enum.TryParse<ImportSource>(source, ignoreCase: true, out _))
            .When(request => !string.IsNullOrEmpty(request.Source))
            .WithMessage("Непознат източник. Възможните са: "
                + string.Join(", ", Enum.GetNames<ImportSource>()));

        RuleFor(request => request.Currency!)
            .Must(valuta => valuta.Equals("EUR", StringComparison.OrdinalIgnoreCase)
                || valuta.Equals("BGN", StringComparison.OrdinalIgnoreCase))
            .When(request => !string.IsNullOrEmpty(request.Currency))
            .WithMessage("Валутата на файла е EUR или BGN.");

        RuleForEach(request => request.Mapping!)
            .Must(red => red.Index >= 0)
            .WithMessage("Индексът на колона не може да е отрицателен.")
            .Must(red => red.Field is null || ImportFields.Poznat(red.Field))
            .WithMessage((_, red) => $"Непознато поле: „{red.Field}“.")
            .When(request => request.Mapping is { Length: > 0 });
    }
}
