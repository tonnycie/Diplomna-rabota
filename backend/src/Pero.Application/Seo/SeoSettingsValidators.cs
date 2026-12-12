using FluentValidation;
using Pero.Domain.Seo;

namespace Pero.Application.Seo;

public class SeoSettingsRequestValidator : AbstractValidator<SeoSettingsRequest>
{
    public SeoSettingsRequestValidator()
    {
        RuleFor(request => request.Templates).NotNull();

        // Проверката за непозната променлива е и тук, освен в услугата: така
        // панелът получава грешка по ПОЛЕ и оцветява точно онзи ред от
        // таблицата с шаблони, вместо да покаже общо съобщение над нея.
        RuleForEach(request => request.Templates).ChildRules(shablon =>
        {
            shablon.RuleFor(red => red.Kind)
                .Must(kind => Enum.TryParse<SeoPageKind>(kind, ignoreCase: true, out _))
                .WithMessage("Непознат вид страница.");

            shablon.RuleFor(red => red.Title)
                .Must((red, zaglavie) => BezNepoznati(red.Kind, zaglavie))
                .WithMessage(red => Saobshtenie(red.Kind, red.Title))
                .When(red => Enum.TryParse<SeoPageKind>(red.Kind, ignoreCase: true, out _));

            shablon.RuleFor(red => red.Description)
                .Must((red, opisanie) => BezNepoznati(red.Kind, opisanie))
                .WithMessage(red => Saobshtenie(red.Kind, red.Description))
                .When(red => Enum.TryParse<SeoPageKind>(red.Kind, ignoreCase: true, out _));

            shablon.RuleFor(red => red.Title).MaximumLength(300);
            shablon.RuleFor(red => red.Description).MaximumLength(600);
        });

        RuleFor(request => request.AlternateName).MaximumLength(200);
        RuleFor(request => request.LegalName).MaximumLength(300);
        RuleFor(request => request.VatId).MaximumLength(32);
        RuleFor(request => request.City).MaximumLength(100);
        RuleFor(request => request.PostalCode).MaximumLength(16);

        // Държавата е двубуквен код по ISO 3166-1: разметката го иска такъв, а
        // „България“ в полето би дала невалиден `addressCountry`.
        RuleFor(request => request.Country)
            .Matches("^[A-Za-z]{2}$")
            .WithMessage("Двубуквен код на държава, например BG.")
            .When(request => !string.IsNullOrWhiteSpace(request.Country));

        RuleFor(request => request.CanonicalOrigin)
            .Must(SamoProizhod)
            .WithMessage("Произходът е пълен адрес: https://pero.bg, без път след домейна.")
            .When(request => !string.IsNullOrWhiteSpace(request.CanonicalOrigin));

        // Профилите ИМАТ път: https://facebook.com/pero. Затова друго правило,
        // не същото като за произхода.
        RuleForEach(request => request.SameAs)
            .Must(adres => string.IsNullOrWhiteSpace(adres) || PalenAdres(adres))
            .WithMessage("Профилът е пълен адрес, започващ с https://.");

        RuleFor(request => request.RobotsTxt).MaximumLength(2000);
    }

    private static bool BezNepoznati(string kind, string? shablon) =>
        !Enum.TryParse<SeoPageKind>(kind, ignoreCase: true, out var vid)
        || SeoTemplate.Nepoznati(shablon, vid).Count == 0;

    private static string Saobshtenie(string kind, string? shablon)
    {
        if (!Enum.TryParse<SeoPageKind>(kind, ignoreCase: true, out var vid))
        {
            return "Непознат вид страница.";
        }

        var nepoznati = SeoTemplate.Nepoznati(shablon, vid);

        return $"Непозната променлива: {string.Join(", ", nepoznati.Select(ime => "{{" + ime + "}}"))}."
            + $" Позволените са: {string.Join(", ", SeoTemplate.Promenlivi(vid))}.";
    }

    private static bool PalenAdres(string? stoynost) =>
        Uri.TryCreate(stoynost, UriKind.Absolute, out var adres)
        && (adres.Scheme == Uri.UriSchemeHttp || adres.Scheme == Uri.UriSchemeHttps);

    /// <summary>
    /// Пълен адрес само със схема и хост. Път след домейна се отказва: той би
    /// се слепил с пътя на страницата и би дал двоен префикс в каноничния
    /// адрес.
    /// </summary>
    private static bool SamoProizhod(string? stoynost) =>
        PalenAdres(stoynost)
        && new Uri(stoynost!).AbsolutePath is "/" or "";
}
