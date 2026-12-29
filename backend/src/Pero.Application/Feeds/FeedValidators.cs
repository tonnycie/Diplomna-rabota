using FluentValidation;
using Pero.Domain.Catalog;
using Pero.Domain.Feeds;

namespace Pero.Application.Feeds;

public class FeedSaveRequestValidator : AbstractValidator<FeedSaveRequest>
{
    public FeedSaveRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Името на фида е задължително.")
            .MaximumLength(Feed.NameMaxLength)
            .WithMessage($"Името е до {Feed.NameMaxLength} знака.");

        RuleFor(request => request.Kind)
            .NotEmpty().WithMessage("Видът е задължителен.")
            .Must(vid => Enum.TryParse<FeedKind>(vid, ignoreCase: true, out _))
            .WithMessage("Непознат вид фид. Възможните са: "
                + string.Join(", ", Enum.GetNames<FeedKind>()));

        RuleFor(request => request.Format)
            .NotEmpty().WithMessage("Форматът е задължителен.")
            .Must(format => Enum.TryParse<FeedFormat>(format, ignoreCase: true, out _))
            .WithMessage("Непознат формат. Възможните са: "
                + string.Join(", ", Enum.GetNames<FeedFormat>()));

        RuleFor(request => request.IntervalMinutes)
            .Must(interval => FeedIntervals.Pozvoleni.Contains(interval))
            .WithMessage("Интервалът е един от: 30 мин, 1 ч, 3 ч, 6 ч, 12 ч, 24 ч, седмично.");

        RuleForEach(request => request.Columns!)
            .Must(pole => FeedPolja.Vsichki.Contains(pole, StringComparer.Ordinal))
            .WithMessage((_, pole) => $"Непознато поле: „{pole}“. Възможните са: "
                + string.Join(", ", FeedPolja.Vsichki))
            .When(request => request.Columns is { Length: > 0 });

        RuleForEach(request => request.Filters!.Kinds)
            .Must(vid => Enum.TryParse<ProductKind>(vid, ignoreCase: true, out _))
            .WithMessage("Непознат тип продукт. Възможните са: "
                + string.Join(", ", Enum.GetNames<ProductKind>()))
            .When(request => request.Filters?.Kinds is { Length: > 0 });
    }
}
