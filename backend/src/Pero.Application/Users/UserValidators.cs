using FluentValidation;
using Pero.Domain.Common;

namespace Pero.Application.Users;

public class UserQueryValidator : AbstractValidator<UserQuery>
{
    public UserQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThan(0).WithMessage("Страницата започва от 1.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, 200)
            .WithMessage("Размерът на страницата е между 1 и 200.");

        RuleFor(query => query.Search)
            .MaximumLength(256).WithMessage("Търсенето е твърде дълго.");

        // Непозната роля във филтъра би върнала празен списък без да каже
        // защо — изглежда като „няма такива потребители“.
        RuleFor(query => query.Role)
            .Must(rolya => string.IsNullOrWhiteSpace(rolya)
                || Roles.All.Contains(rolya, StringComparer.Ordinal))
            .WithMessage("Няма такава роля.");
    }
}

public class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("Имейлът е задължителен.")
            .EmailAddress().WithMessage("Имейлът не е валиден.")
            .MaximumLength(256).WithMessage("Имейлът е твърде дълъг.");

        RuleFor(request => request.FirstName)
            .MaximumLength(100).WithMessage("Името е твърде дълго.");

        RuleFor(request => request.LastName)
            .MaximumLength(100).WithMessage("Фамилията е твърде дълга.");

        RuleFor(request => request.Role)
            .NotEmpty().WithMessage("Ролята е задължителна.")
            .Must(rolya => Roles.All.Contains(rolya, StringComparer.Ordinal))
            .WithMessage("Няма такава роля.");
    }
}

public class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(request => request.FirstName)
            .MaximumLength(100).WithMessage("Името е твърде дълго.");

        RuleFor(request => request.LastName)
            .MaximumLength(100).WithMessage("Фамилията е твърде дълга.");

        // Ролята е задължителна и трябва да е от трите. Проверката е и в
        // UserService, защото услугата не бива да разчита, че някой я е
        // извикал през валидирана заявка.
        RuleFor(request => request.Role)
            .NotEmpty().WithMessage("Ролята е задължителна.")
            .Must(rolya => Roles.All.Contains(rolya, StringComparer.Ordinal))
            .WithMessage("Няма такава роля.");
    }
}
