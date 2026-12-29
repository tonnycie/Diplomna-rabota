using FluentValidation;
using Pero.Domain.Catalog;
using Pero.Domain.Common;

namespace Pero.Application.Catalog;

/// <summary>
/// Правилата за новите полета (долно описание, ЧЗВ, банер, подредба) са едни
/// и същи при създаване и при промяна — затова са на едно място, а двата
/// валидатора ги викат.
/// </summary>
internal static class KategoriyaSadarzhanie
{
    /// <summary>До толкова ЧЗВ реда: блокът е акордеон, не база знания.</summary>
    public const int NayMnogoChzv = 30;

    public static void Pravila<T>(
        AbstractValidator<T> validator,
        Func<T, string?> bottomDescription,
        Func<T, string?> faqTitle,
        Func<T, string?> defaultSort,
        Func<T, IReadOnlyList<CategoryFaqRow>?> faqs)
    {
        // Като описанието: колоната е nvarchar(max), таванът е само тук.
        validator.RuleFor(request => bottomDescription(request))
            .MaximumLength(8_000).WithMessage("Долното описание е до 8000 знака.")
            .OverridePropertyName("bottomDescription");

        validator.RuleFor(request => faqTitle(request))
            .MaximumLength(200).WithMessage("Продължението на заглавието е до 200 знака.")
            .OverridePropertyName("faqTitle");

        // Непозната подредба се отказва, не се подменя тихо — същото правило
        // като `?sort=` на витрината (вж. CatalogSort.Poznato).
        validator.RuleFor(request => defaultSort(request))
            .Must(CatalogSort.Poznato)
            .WithMessage(
                "Непозната подредба. Позволени: " + string.Join(", ", CatalogSort.Vsichki) + ".")
            .OverridePropertyName("defaultSort");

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

public class CategoryCreateRequestValidator : AbstractValidator<CategoryCreateRequest>
{
    public CategoryCreateRequestValidator()
    {
        KategoriyaSadarzhanie.Pravila<CategoryCreateRequest>(
            this,
            request => request.BottomDescription,
            request => request.FaqTitle,
            request => request.DefaultSort,
            request => request.Faqs);

        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Името е задължително.")
            .MaximumLength(200).WithMessage("Името е до 200 знака.");

        // Име, от което не излиза адрес: „!!!“, само цифри и знаци,
        // емотикони. Проверява се тук, за да е грешка по поле, а не изненада
        // в услугата — и само когато адресът не е написан ръчно.
        RuleFor(request => request.Name)
            .Must(ime => Slug.Create(ime).Length > 0)
            .When(request => string.IsNullOrWhiteSpace(request.Slug)
                && !string.IsNullOrWhiteSpace(request.Name))
            .WithMessage("От това име не излиза адрес. Напиши адреса ръчно.");

        RuleFor(request => request.Slug!)
            .MaximumLength(200).WithMessage("Адресът е до 200 знака.")
            .Must(slug => Slug.Create(slug).Length > 0)
            .When(request => !string.IsNullOrWhiteSpace(request.Slug))
            .WithMessage("Този адрес не остава нищо след изчистването.");

        RuleFor(request => request.MetaTitle)
            .MaximumLength(200).WithMessage("SEO заглавието е до 200 знака.");

        RuleFor(request => request.MetaDescription)
            .MaximumLength(400).WithMessage("SEO описанието е до 400 знака.");

        // Колоната е nvarchar(max) — таван има само тук. Без него един PUT
        // слага в базата толкова текст, колкото мине през тялото.
        RuleFor(request => request.Description)
            .MaximumLength(8_000).WithMessage("Описанието е до 8000 знака.");
    }
}

public class CategoryUpdateRequestValidator : AbstractValidator<CategoryUpdateRequest>
{
    public CategoryUpdateRequestValidator()
    {
        KategoriyaSadarzhanie.Pravila<CategoryUpdateRequest>(
            this,
            request => request.BottomDescription,
            request => request.FaqTitle,
            request => request.DefaultSort,
            request => request.Faqs);

        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Името е задължително.")
            .MaximumLength(200).WithMessage("Името е до 200 знака.");

        // Тук празният адрес значи „остави стария“, затова името не се
        // проверява за транслитерация: адрес вече има.
        RuleFor(request => request.Slug!)
            .MaximumLength(200).WithMessage("Адресът е до 200 знака.")
            .Must(slug => Slug.Create(slug).Length > 0)
            .When(request => !string.IsNullOrWhiteSpace(request.Slug))
            .WithMessage("Този адрес не остава нищо след изчистването.");

        RuleFor(request => request.MetaTitle)
            .MaximumLength(200).WithMessage("SEO заглавието е до 200 знака.");

        RuleFor(request => request.MetaDescription)
            .MaximumLength(400).WithMessage("SEO описанието е до 400 знака.");

        RuleFor(request => request.Description)
            .MaximumLength(8_000).WithMessage("Описанието е до 8000 знака.");
    }
}

public class CategoryTableQueryValidator : AbstractValidator<CategoryTableQuery>
{
    public CategoryTableQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThan(0).WithMessage("Страницата започва от 1.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, CatalogLimits.RedoveNaStranicaVPanela)
            .WithMessage(
                $"Размерът на страницата е между 1 и {CatalogLimits.RedoveNaStranicaVPanela}.");

        RuleFor(query => query.Search)
            .MaximumLength(256).WithMessage("Търсенето е твърде дълго.");

        // Непознато поле се отказва, не се подменя тихо — както при марките.
        RuleFor(query => query.Sort!)
            .Must(pole => CategoryTableSortFields.All.Contains(pole, StringComparer.Ordinal))
            .When(query => !string.IsNullOrWhiteSpace(query.Sort))
            .WithMessage(
                "Непознато поле за подредба: " + string.Join(", ", CategoryTableSortFields.All));
    }
}

public class CategoryBulkRequestValidator : AbstractValidator<CategoryBulkRequest>
{
    public CategoryBulkRequestValidator()
    {
        RuleFor(request => request.Action)
            .Must(deystvie => CategoryBulkActions.All.Contains(deystvie, StringComparer.Ordinal))
            .WithMessage(
                "Непознато действие. Позволени: " + string.Join(", ", CategoryBulkActions.All) + ".");

        RuleFor(request => request.Ids)
            .NotEmpty().WithMessage("Избери поне една категория.");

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

public class CategoryMoveRequestValidator : AbstractValidator<CategoryMoveRequest>
{
    public CategoryMoveRequestValidator()
    {
        RuleFor(request => request.Position)
            .GreaterThanOrEqualTo(0).WithMessage("Позицията започва от 0.")
            .When(request => request.Position.HasValue);
    }
}

public class CategoryReorderRequestValidator : AbstractValidator<CategoryReorderRequest>
{
    public CategoryReorderRequestValidator()
    {
        RuleFor(request => request.Ids)
            .NotNull().WithMessage("Липсва списъкът с подредбата.");

        RuleForEach(request => request.Ids)
            .NotEqual(Guid.Empty).WithMessage("Празно ид в подредбата.");
    }
}

public class CategoryAttributesRequestValidator : AbstractValidator<CategoryAttributesRequest>
{
    public CategoryAttributesRequestValidator()
    {
        RuleFor(request => request.Attributes)
            .NotNull().WithMessage("Липсва списъкът с филтрите.");

        RuleForEach(request => request.Attributes)
            .Must(vrazka => vrazka.AttributeId != Guid.Empty)
            .WithMessage("Празно ид в списъка с филтрите.");

        // Един атрибут два пъти значи два филтъра с едно име в лентата
        // отстрани. Тук става грешка по поле, вместо изненада от съставния
        // ключ в базата.
        RuleFor(request => request.Attributes)
            .Must(spisak => spisak
                .Select(vrazka => vrazka.AttributeId)
                .Distinct()
                .Count() == spisak.Count)
            .When(request => request.Attributes is not null)
            .WithMessage("Един атрибут е посочен два пъти.");
    }
}
