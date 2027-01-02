using FluentValidation;
using Pero.Domain.Common;

namespace Pero.Application.Users;

public class CreateRoleRequestValidator : AbstractValidator<CreateRoleRequest>
{
    public CreateRoleRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Името на ролята е задължително.")
            .MaximumLength(100).WithMessage("Името на ролята е твърде дълго.");

        RuleFor(request => request.Description)
            .MaximumLength(300).WithMessage("Описанието е твърде дълго.");

        RuleFor(request => request.Policies).Prava();
    }
}

public class UpdateRoleRequestValidator : AbstractValidator<UpdateRoleRequest>
{
    public UpdateRoleRequestValidator()
    {
        RuleFor(request => request.Description)
            .MaximumLength(300).WithMessage("Описанието е твърде дълго.");

        RuleFor(request => request.Policies).Prava();
    }
}

internal static class RolePravila
{
    /// <summary>
    /// Права ⊆ петте политики. Роля БЕЗ права е позволена (Афилиейт е точно
    /// такава) — витринна роля, която не отключва нищо в панела.
    /// </summary>
    public static IRuleBuilderOptions<T, string[]> Prava<T>(
        this IRuleBuilder<T, string[]> pravilo) =>
        pravilo
            .NotNull().WithMessage("Правата са задължителни (може и празен списък).")
            .Must(prava => prava.All(pravo =>
                Policies.All.Contains(pravo.Trim(), StringComparer.Ordinal)))
            .WithMessage("Има непознато право. Правата са петте политики на панела.");
}
