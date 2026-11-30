using FluentValidation;

namespace Pero.Application.Auth;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("Имейлът е задължителен.")
            .EmailAddress().WithMessage("Имейлът не е валиден.")
            .MaximumLength(256).WithMessage("Имейлът е твърде дълъг.");

        RuleFor(request => request.Password)
            .NotEmpty().WithMessage("Паролата е задължителна.")
            .MaximumLength(256).WithMessage("Паролата е твърде дълга.");
    }
}