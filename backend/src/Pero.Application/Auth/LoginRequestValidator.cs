using FluentValidation;

namespace Pero.Application.Auth;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        // Без проверка за имейл формат: полето приема и потребителско име
        // (решение 5). Кое от двете е, казва знакът @ — в услугата.
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("Потребителското име или имейлът е задължителен.")
            .MaximumLength(256).WithMessage("Стойността е твърде дълга.");

        RuleFor(request => request.Password)
            .NotEmpty().WithMessage("Паролата е задължителна.")
            .MaximumLength(256).WithMessage("Паролата е твърде дълга.");
    }
}