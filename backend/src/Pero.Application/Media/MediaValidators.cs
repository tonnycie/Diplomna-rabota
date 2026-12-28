using FluentValidation;
using Pero.Domain.Media;

namespace Pero.Application.Media;

public class MediaQueryValidator : AbstractValidator<MediaQuery>
{
    public MediaQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThan(0).WithMessage("Страницата започва от 1.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, 100).WithMessage("Размерът на страницата е между 1 и 100.");

        RuleFor(query => query.Search)
            .MaximumLength(256).WithMessage("Търсенето е твърде дълго.");

        RuleFor(query => query.Kind)
            .Must(kind => string.IsNullOrEmpty(kind) || Enum.TryParse<MediaKind>(kind, out _))
            .WithMessage("Непознат вид файл.");

        // Двете вървят само заедно (Р226): половин двойка е половин въпрос.
        RuleFor(query => query)
            .Must(query => (query.Year is null) == (query.Month is null))
            .WithName(nameof(MediaQuery.Month))
            .WithMessage("Месецът върви с годината.");

        RuleFor(query => query.Month)
            .InclusiveBetween(1, 12).WithMessage("Месецът е от 1 до 12.")
            .When(query => query.Month is not null);

        RuleFor(query => query.Year)
            .InclusiveBetween(2020, 2100).WithMessage("Провери годината.")
            .When(query => query.Year is not null);
    }
}

public class MediaUpdateRequestValidator : AbstractValidator<MediaUpdateRequest>
{
    public MediaUpdateRequestValidator()
    {
        // Алт текстът не е задължителен ТУК нарочно: задължителен още при
        // качването кара хората да пишат „снимка1“, само за да затворят
        // формата. Изисква се при публикуване на продукта — там липсата му
        // има цена, която се вижда.
        RuleFor(request => request.AltText)
            .MaximumLength(512).WithMessage("Алт текстът е до 512 знака.");

        RuleFor(request => request.Title)
            .MaximumLength(256).WithMessage("Заглавието е до 256 знака.");

        RuleFor(request => request.ShortDescription)
            .MaximumLength(512).WithMessage("Краткото описание е до 512 знака.");

        // Колоната е nvarchar(max) — таван има само тук. Без него един PUT
        // слага в базата толкова текст, колкото мине през тялото на заявката.
        RuleFor(request => request.LongDescription)
            .MaximumLength(8_000).WithMessage("Дългото описание е до 8000 знака.");
    }
}
