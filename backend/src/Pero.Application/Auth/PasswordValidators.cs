using FluentValidation;

namespace Pero.Application.Auth;

/// <summary>
/// Общите правила за нова парола.
/// Силата се проверява от Identity, не тук: правилата са зададени на едно
/// място в `AddIdentityCore` и преписването им във валидатора прави две
/// места, които мълчаливо се разминават. Остава само онова, което Identity
/// не казва — че полето е попълнено и не е абсурдно дълго.
/// </summary>
internal static class PasswordRules
{
    private const int MinimalnaDalzhina = 10;

    // Горна граница заради bcrypt-подобното хеширане: много дълъг вход е
    // безсмислена работа за сървъра, а и покана за претоварване.
    private const int MaksimalnaDalzhina = 128;

    public static IRuleBuilderOptions<T, string> NovaParola<T>(
        this IRuleBuilder<T, string> pravilo) =>
        pravilo
            .NotEmpty().WithMessage("Новата парола е задължителна.")
            .MinimumLength(MinimalnaDalzhina)
                .WithMessage($"Паролата трябва да е поне {MinimalnaDalzhina} знака.")
            .MaximumLength(MaksimalnaDalzhina)
                .WithMessage($"Паролата е твърде дълга (до {MaksimalnaDalzhina} знака).");
}

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(request => request.CurrentPassword)
            .NotEmpty().WithMessage("Текущата парола е задължителна.")
            .MaximumLength(256).WithMessage("Текущата парола е твърде дълга.");

        RuleFor(request => request.NewPassword).NovaParola();

        RuleFor(request => request.NewPassword)
            .NotEqual(request => request.CurrentPassword)
            .WithMessage("Новата парола трябва да е различна от текущата.");
    }
}

public class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("Имейлът е задължителен.")
            .EmailAddress().WithMessage("Имейлът не е валиден.")
            .MaximumLength(256).WithMessage("Имейлът е твърде дълъг.");
    }
}

public class AcceptInviteRequestValidator : AbstractValidator<AcceptInviteRequest>
{
    public AcceptInviteRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("Имейлът е задължителен.")
            .EmailAddress().WithMessage("Имейлът не е валиден.")
            .MaximumLength(256).WithMessage("Имейлът е твърде дълъг.");

        RuleFor(request => request.Token)
            .NotEmpty().WithMessage("Поканата е непълна.")
            .MaximumLength(1024).WithMessage("Поканата е невалидна.");

        RuleFor(request => request.Password).NovaParola();
    }
}

public class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("Имейлът е задължителен.")
            .EmailAddress().WithMessage("Имейлът не е валиден.")
            .MaximumLength(256).WithMessage("Имейлът е твърде дълъг.");

        RuleFor(request => request.Token)
            .NotEmpty().WithMessage("Връзката е непълна.")
            // Токенът на Identity е под килобайт; по-дълъг вход е или счупен
            // адрес, или някой, който пробва колко приема полето.
            .MaximumLength(1024).WithMessage("Връзката е невалидна.");

        RuleFor(request => request.NewPassword).NovaParola();
    }
}

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("Имейлът е задължителен.")
            .EmailAddress().WithMessage("Имейлът не е валиден.")
            .MaximumLength(256).WithMessage("Имейлът е твърде дълъг.");

        RuleFor(request => request.Password).NovaParola();

        // Имената не са задължителни: клиент, който бърза, попълва само имейл
        // и парола, а името се иска при първата поръчка — куриерът го носи на
        // товарителницата, не профилът.
        RuleFor(request => request.FirstName)
            .MaximumLength(100).WithMessage("Името е твърде дълго.");

        RuleFor(request => request.LastName)
            .MaximumLength(100).WithMessage("Фамилията е твърде дълга.");
    }
}

public class ConfirmEmailRequestValidator : AbstractValidator<ConfirmEmailRequest>
{
    public ConfirmEmailRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty().WithMessage("Имейлът е задължителен.")
            .EmailAddress().WithMessage("Имейлът не е валиден.")
            .MaximumLength(256).WithMessage("Имейлът е твърде дълъг.");

        RuleFor(request => request.Token)
            .NotEmpty().WithMessage("Връзката е непълна.")
            .MaximumLength(1024).WithMessage("Връзката е невалидна.");
    }
}
