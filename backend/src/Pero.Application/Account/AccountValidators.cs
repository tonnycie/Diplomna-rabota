using FluentValidation;
using Pero.Application.Auth;

namespace Pero.Application.Account;

public class ChangeUsernameRequestValidator : AbstractValidator<ChangeUsernameRequest>
{
    public ChangeUsernameRequestValidator()
    {
        RuleFor(request => request.Username).PotrebitelskoIme();
    }
}

public class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(request => request.FirstName)
            .MaximumLength(100).WithMessage("Името е твърде дълго.");

        RuleFor(request => request.LastName)
            .MaximumLength(100).WithMessage("Фамилията е твърде дълга.");

        // Форматът НЕ се проверява (нито с регулярен израз, нито по държава):
        // телефонните номера имат твърде много законни форми — с код на
        // държавата, с интервали, с наставка за вътрешна линия — и всеки
        // израз, който ги описва, отхвърля нечий истински номер. Куриерът
        // така или иначе звъни на човек, не на формат.
        RuleFor(request => request.Phone)
            .MaximumLength(30).WithMessage("Телефонът е твърде дълъг.");
    }
}

/// <summary>
/// Валидаторът пази ДЪЛЖИНИТЕ и задължителните полета на формата; пълнотата за
/// доставка и за фактуриране е работа на `AddressRules` в домейна.
///
/// Разделението е нарочно: адрес, който не става за фактуриране, пак трябва да
/// може да се ЗАПИШЕ — клиентът го попълва на две сядания, а форма, която не
/// пуска непълен адрес, го кара да започне отначало.
/// </summary>
public class AddressInputValidator : AbstractValidator<AddressInput>
{
    public AddressInputValidator()
    {
        RuleFor(request => request.Label)
            .NotEmpty().WithMessage("Дай име на адреса — например „Вкъщи“.")
            .MaximumLength(60).WithMessage("Името на адреса е твърде дълго.");

        RuleFor(request => request.RecipientName)
            .NotEmpty().WithMessage("Получателят е задължителен.")
            .MaximumLength(200).WithMessage("Името на получателя е твърде дълго.");

        RuleFor(request => request.Phone)
            .NotEmpty().WithMessage("Телефонът е задължителен — куриерът звъни преди доставка.")
            .MaximumLength(30).WithMessage("Телефонът е твърде дълъг.");

        RuleFor(request => request.Country)
            .NotEmpty().WithMessage("Държавата е задължителна.")
            .MaximumLength(60).WithMessage("Държавата е твърде дълга.");

        RuleFor(request => request.City)
            .NotEmpty().WithMessage("Градът е задължителен.")
            .MaximumLength(120).WithMessage("Градът е твърде дълъг.");

        RuleFor(request => request.PostalCode)
            .NotEmpty().WithMessage("Пощенският код е задължителен.")
            .MaximumLength(20).WithMessage("Пощенският код е твърде дълъг.");

        RuleFor(request => request.Line1)
            .NotEmpty().WithMessage("Адресът е задължителен.")
            .MaximumLength(300).WithMessage("Адресът е твърде дълъг.");

        RuleFor(request => request.Line2)
            .MaximumLength(300).WithMessage("Вторият ред е твърде дълъг.");

        RuleFor(request => request.CompanyName)
            .MaximumLength(200).WithMessage("Името на фирмата е твърде дълго.");

        // ЕИК и ДДС номерът се проверяват само по дължина. Проверка на
        // контролната сума на ЕИК (чл. 23 от ЗТРРЮЛНЦ) е възможна, но клон на
        // чужда фирма има друг формат, а магазинът продава и в чужбина —
        // отхвърлен законен номер струва поръчка.
        RuleFor(request => request.CompanyRegistrationNumber)
            .MaximumLength(20).WithMessage("ЕИК е твърде дълъг.");

        RuleFor(request => request.CompanyVatNumber)
            .MaximumLength(20).WithMessage("ДДС номерът е твърде дълъг.");

        RuleFor(request => request.CompanyResponsiblePerson)
            .MaximumLength(200).WithMessage("Името на отговорното лице е твърде дълго.");
    }
}
