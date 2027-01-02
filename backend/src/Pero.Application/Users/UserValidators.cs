using FluentValidation;
using Pero.Application.Auth;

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

        // Ролята вече не се проверява срещу списък (решение 8): ролите са
        // редове в базата и се менят от екрана „Роли“. Непозната роля дава
        // празен списък — а броячите, от които идва филтърът, пращат само
        // съществуващи.
        RuleFor(query => query.Role)
            .MaximumLength(256).WithMessage("Ролята е твърде дълга.");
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

        // Съществува ли ролята, проверява услугата в базата (решение 2):
        // валидаторът няма как да знае кои роли е добавил екранът „Роли“.
        RuleFor(request => request.Role)
            .NotEmpty().WithMessage("Ролята е задължителна.")
            .MaximumLength(256).WithMessage("Ролята е твърде дълга.");

        // Незадължително: празното се извежда от имейла (решение 5).
        When(request => !string.IsNullOrWhiteSpace(request.Username), () =>
            RuleFor(request => request.Username!).PotrebitelskoIme());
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

        // Ролята е задължителна; дали съществува, казва базата — проверката е
        // в UserService, защото услугата не бива да разчита, че някой я е
        // извикал през валидирана заявка.
        RuleFor(request => request.Role)
            .NotEmpty().WithMessage("Ролята е задължителна.")
            .MaximumLength(256).WithMessage("Ролята е твърде дълга.");
    }
}
