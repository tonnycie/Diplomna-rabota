using FluentValidation;
using Pero.Domain.Catalog;
using Pero.Domain.Common;

namespace Pero.Application.Catalog;

public class BrandQueryValidator : AbstractValidator<BrandQuery>
{
    public BrandQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThan(0).WithMessage("Страницата започва от 1.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, CatalogLimits.RedoveNaStranicaVPanela)
            .WithMessage($"Размерът на страницата е между 1 и {CatalogLimits.RedoveNaStranicaVPanela}.");

        RuleFor(query => query.Search)
            .MaximumLength(256).WithMessage("Търсенето е твърде дълго.");

        // Непознато поле се отказва, вместо да се подмени тихо с
        // подразбирането: иначе таблицата показва подредба, която не е
        // поискана, и човекът вярва на реда, който вижда.
        RuleFor(query => query.Sort!)
            .Must(pole => BrandSortFields.All.Contains(pole, StringComparer.Ordinal))
            .When(query => !string.IsNullOrWhiteSpace(query.Sort))
            .WithMessage("Непознато поле за подредба: " + string.Join(", ", BrandSortFields.All));
    }
}

/// <summary>
/// Правилата за името, адреса и SEO полетата са едни и същи за марка и за
/// серия, и за създаване и за промяна. Разликата е само дали празният адрес
/// значи „извади го от името“ (при създаване) или „остави стария“ (при
/// промяна) — затова проверката на името за транслитерация е само в първия
/// случай.
/// </summary>
internal static class TaxonomyRules
{
    public static IRuleBuilderOptions<T, string> Ime<T>(IRuleBuilder<T, string> pravilo) =>
        pravilo
            .NotEmpty().WithMessage("Името е задължително.")
            .MaximumLength(200).WithMessage("Името е до 200 знака.");

    /// <summary>
    /// Видът на тага. Проверява се тук, за да е грешка по поле: услугата
    /// после го разбора без уговорки.
    /// </summary>
    public static IRuleBuilderOptions<T, string> Vid<T>(IRuleBuilder<T, string> pravilo) =>
        pravilo
            .NotEmpty().WithMessage("Видът е задължителен.")
            .Must(vid => Enum.TryParse<TagKind>(vid, ignoreCase: true, out _))
            .WithMessage("Непознат вид таг. Възможните са: "
                + string.Join(", ", Enum.GetNames<TagKind>()));

    public static IRuleBuilderOptions<T, string> Adres<T>(IRuleBuilder<T, string> pravilo) =>
        pravilo
            .MaximumLength(200).WithMessage("Адресът е до 200 знака.")
            .Must(slug => Slug.Create(slug).Length > 0)
            .WithMessage("Този адрес не остава нищо след изчистването.");
}

/// <summary>
/// Правилата за новите полета (долно описание, ЧЗВ) са едни и същи при
/// създаване и при промяна — затова са на едно място, а двата валидатора ги
/// викат. Огледало на категорийното `KategoriyaSadarzhanie`.
/// </summary>
internal static class MarkaSadarzhanie
{
    /// <summary>До толкова ЧЗВ реда: блокът е акордеон, не база знания.</summary>
    public const int NayMnogoChzv = 30;

    public static void Pravila<T>(
        AbstractValidator<T> validator,
        Func<T, string?> bottomDescription,
        Func<T, string?> faqTitle,
        Func<T, IReadOnlyList<BrandFaqRow>?> faqs)
    {
        // Като описанието: колоната е nvarchar(max), таванът е само тук.
        validator.RuleFor(request => bottomDescription(request))
            .MaximumLength(8_000).WithMessage("Долното описание е до 8000 знака.")
            .OverridePropertyName("bottomDescription");

        validator.RuleFor(request => faqTitle(request))
            .MaximumLength(200).WithMessage("Продължението на заглавието е до 200 знака.")
            .OverridePropertyName("faqTitle");

        validator.RuleFor(request => faqs(request)!)
            .Must(spisak => spisak.Count <= NayMnogoChzv)
            .When(request => faqs(request) is not null)
            .WithMessage($"Често задаваните въпроси са до {NayMnogoChzv} реда.")
            .OverridePropertyName("faqs");

        validator.RuleForEach(request => faqs(request))
            .ChildRules(red =>
            {
                red.RuleFor(chzv => chzv.Question)
                    .NotEmpty().WithMessage("Въпросът е задължителен.")
                    .MaximumLength(300).WithMessage("Въпросът е до 300 знака.");

                red.RuleFor(chzv => chzv.Answer)
                    .NotEmpty().WithMessage("Отговорът е задължителен.")
                    .MaximumLength(4_000).WithMessage("Отговорът е до 4000 знака.");
            })
            .OverridePropertyName("faqs");
    }
}

public class BrandCreateRequestValidator : AbstractValidator<BrandCreateRequest>
{
    public BrandCreateRequestValidator()
    {
        MarkaSadarzhanie.Pravila<BrandCreateRequest>(
            this,
            request => request.BottomDescription,
            request => request.FaqTitle,
            request => request.Faqs);

        TaxonomyRules.Ime(RuleFor(request => request.Name));

        RuleFor(request => request.Name)
            .Must(ime => Slug.Create(ime).Length > 0)
            .When(request => string.IsNullOrWhiteSpace(request.Slug)
                && !string.IsNullOrWhiteSpace(request.Name))
            .WithMessage("От това име не излиза адрес. Напиши адреса ръчно.");

        TaxonomyRules.Adres(RuleFor(request => request.Slug!))
            .When(request => !string.IsNullOrWhiteSpace(request.Slug));

        RuleFor(request => request.MetaTitle)
            .MaximumLength(200).WithMessage("SEO заглавието е до 200 знака.");

        RuleFor(request => request.MetaDescription)
            .MaximumLength(400).WithMessage("SEO описанието е до 400 знака.");

        RuleFor(request => request.Description)
            .MaximumLength(8_000).WithMessage("Описанието е до 8000 знака.");
    }
}

public class BrandUpdateRequestValidator : AbstractValidator<BrandUpdateRequest>
{
    public BrandUpdateRequestValidator()
    {
        MarkaSadarzhanie.Pravila<BrandUpdateRequest>(
            this,
            request => request.BottomDescription,
            request => request.FaqTitle,
            request => request.Faqs);

        TaxonomyRules.Ime(RuleFor(request => request.Name));

        TaxonomyRules.Adres(RuleFor(request => request.Slug!))
            .When(request => !string.IsNullOrWhiteSpace(request.Slug));

        RuleFor(request => request.SortOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Подредбата започва от 0.")
            .When(request => request.SortOrder.HasValue);

        RuleFor(request => request.MetaTitle)
            .MaximumLength(200).WithMessage("SEO заглавието е до 200 знака.");

        RuleFor(request => request.MetaDescription)
            .MaximumLength(400).WithMessage("SEO описанието е до 400 знака.");

        RuleFor(request => request.Description)
            .MaximumLength(8_000).WithMessage("Описанието е до 8000 знака.");
    }
}

public class BrandBulkRequestValidator : AbstractValidator<BrandBulkRequest>
{
    public BrandBulkRequestValidator()
    {
        RuleFor(request => request.Action)
            .Must(deystvie => BrandBulkActions.All.Contains(deystvie, StringComparer.Ordinal))
            .WithMessage(
                "Непознато действие. Позволени: " + string.Join(", ", BrandBulkActions.All) + ".");

        RuleFor(request => request.Ids)
            .NotEmpty().WithMessage("Избери поне една марка.");

        RuleForEach(request => request.Ids)
            .NotEqual(Guid.Empty).WithMessage("Празно ид в избора.");

        // Изборът идва от таблицата, а тя показва най-много колкото една
        // страница в панела — по-дълъг списък не е от нея.
        RuleFor(request => request.Ids)
            .Must(idta => idta.Count <= CatalogLimits.RedoveNaStranicaVPanela)
            .When(request => request.Ids is not null)
            .WithMessage($"Най-много {CatalogLimits.RedoveNaStranicaVPanela} реда наведнъж.");
    }
}

public class SeriesCreateRequestValidator : AbstractValidator<SeriesCreateRequest>
{
    public SeriesCreateRequestValidator()
    {
        TaxonomyRules.Ime(RuleFor(request => request.Name));

        RuleFor(request => request.Name)
            .Must(ime => Slug.Create(ime).Length > 0)
            .When(request => string.IsNullOrWhiteSpace(request.Slug)
                && !string.IsNullOrWhiteSpace(request.Name))
            .WithMessage("От това име не излиза адрес. Напиши адреса ръчно.");

        TaxonomyRules.Adres(RuleFor(request => request.Slug!))
            .When(request => !string.IsNullOrWhiteSpace(request.Slug));

        RuleFor(request => request.MetaTitle)
            .MaximumLength(200).WithMessage("SEO заглавието е до 200 знака.");

        RuleFor(request => request.MetaDescription)
            .MaximumLength(400).WithMessage("SEO описанието е до 400 знака.");

        RuleFor(request => request.Description)
            .MaximumLength(8_000).WithMessage("Описанието е до 8000 знака.");
    }
}

public class SeriesUpdateRequestValidator : AbstractValidator<SeriesUpdateRequest>
{
    public SeriesUpdateRequestValidator()
    {
        TaxonomyRules.Ime(RuleFor(request => request.Name));

        TaxonomyRules.Adres(RuleFor(request => request.Slug!))
            .When(request => !string.IsNullOrWhiteSpace(request.Slug));

        RuleFor(request => request.SortOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Подредбата започва от 0.")
            .When(request => request.SortOrder.HasValue);

        RuleFor(request => request.MetaTitle)
            .MaximumLength(200).WithMessage("SEO заглавието е до 200 знака.");

        RuleFor(request => request.MetaDescription)
            .MaximumLength(400).WithMessage("SEO описанието е до 400 знака.");

        RuleFor(request => request.Description)
            .MaximumLength(8_000).WithMessage("Описанието е до 8000 знака.");
    }
}
