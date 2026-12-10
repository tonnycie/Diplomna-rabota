using FluentValidation;

namespace Pero.Application.Seo;

/// <summary>
/// Формата на двата адреса. Проверява се тук, а не в услугата, за да стане
/// грешка по поле: екранът оцветява точно онова поле, което човекът е написал
/// грешно.
/// </summary>
public class RedirectCreateRequestValidator : AbstractValidator<RedirectCreateRequest>
{
    public RedirectCreateRequestValidator()
    {
        RuleFor(zayavka => zayavka.FromPath).Pat();
        RuleFor(zayavka => zayavka.ToPath).Pat();

        RuleFor(zayavka => zayavka.StatusCode)
            .Must(kod => kod is null or 301 or 302)
            .WithMessage("Кодът може да е 301 или 302.");
    }
}

internal static class RedirectPravila
{
    /// <summary>
    /// Пътят е относителен и без параметри. Пълен адрес с домейн не става:
    /// таблицата пази пътища, а посредникът сравнява точно. Параметрите не
    /// са част от страницата (Р35 от Етап 3) и затова не се пренасочват.
    /// </summary>
    public static IRuleBuilderOptions<T, string> Pat<T>(this IRuleBuilder<T, string> pravilo) =>
        pravilo
            .NotEmpty().WithMessage("Адресът е задължителен.")
            .MaximumLength(400).WithMessage("Адресът е до 400 знака.")
            .Must(pat => pat.StartsWith('/'))
                .WithMessage("Адресът започва с „/“ и е без домейн.")
            .Must(pat => !pat.StartsWith("//", StringComparison.Ordinal))
                .WithMessage("Адресът започва с „/“ и е без домейн.")
            .Must(pat => !pat.Contains('?') && !pat.Contains('#'))
                .WithMessage("Адресът е без параметри и без котва.")
            .Must(pat => !pat.Contains("..", StringComparison.Ordinal))
                .WithMessage("Адресът е без „..“.");
}
