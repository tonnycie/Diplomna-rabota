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
