using FluentValidation;

namespace Pero.Application.Audit;

public class AuditQueryValidator : AbstractValidator<AuditQuery>
{
    public AuditQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThan(0).WithMessage("Страницата започва от 1.");

        // Горна граница, защото числото идва от адреса: без нея
        // ?pageSize=1000000 е покана да се изтегли цялата таблица.
        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, 200)
            .WithMessage("Размерът на страницата е между 1 и 200.");

        RuleFor(query => query.Search)
            .MaximumLength(256).WithMessage("Търсенето е твърде дълго.");

        RuleFor(query => query.Action)
            .MaximumLength(64).WithMessage("Действието е твърде дълго.");

        RuleFor(query => query.EntityType)
            .MaximumLength(64).WithMessage("Видът запис е твърде дълъг.");

        RuleFor(query => query.EntityId)
            .MaximumLength(64).WithMessage("Идентификаторът е твърде дълъг.");

        RuleFor(query => query.To)
            .Must((query, to) => query.From is null || to is null || query.From <= to)
            .WithMessage("Началната дата е след крайната.");
    }
}
