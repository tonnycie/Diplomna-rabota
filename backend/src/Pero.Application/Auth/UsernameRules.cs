using FluentValidation;
using Pero.Domain.Identity;

namespace Pero.Application.Auth;

/// <summary>
/// Общото правило за потребителско име (решение 5). Едно място за трите
/// форми, които го приемат: регистрацията, смяната от собствения профил и
/// поканата от панела. Самата проверка на знаците е чистата функция
/// <see cref="Usernames.EValidno"/> — тук е само опаковката за FluentValidation.
/// </summary>
internal static class UsernameRules
{
    public const string Obyasnenie =
        "Потребителското име е от 3 до 30 знака: малки латински букви, цифри и . _ -";

    public static IRuleBuilderOptions<T, string> PotrebitelskoIme<T>(
        this IRuleBuilder<T, string> pravilo) =>
        pravilo
            .NotEmpty().WithMessage("Потребителското име е задължително.")
            .Must(Usernames.EValidno).WithMessage(Obyasnenie);
}
