using FluentValidation;
using Pero.Domain.Catalog;
using Pero.Domain.Common;

namespace Pero.Application.Catalog;

public class AttributeGroupCreateRequestValidator : AbstractValidator<AttributeGroupCreateRequest>
{
    public AttributeGroupCreateRequestValidator()
    {
        TaxonomyRules.Ime(RuleFor(request => request.Name));
    }
}

public class AttributeGroupUpdateRequestValidator : AbstractValidator<AttributeGroupUpdateRequest>
{
    public AttributeGroupUpdateRequestValidator()
    {
        TaxonomyRules.Ime(RuleFor(request => request.Name));

        RuleFor(request => request.SortOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Подредбата започва от 0.")
            .When(request => request.SortOrder.HasValue);
    }
}

public class AttributeGroupReorderRequestValidator : AbstractValidator<AttributeGroupReorderRequest>
{
    public AttributeGroupReorderRequestValidator()
    {
        RuleFor(request => request.Ids).NotNull().WithMessage("Липсва списъкът с подредбата.");

        RuleForEach(request => request.Ids)
            .NotEqual(Guid.Empty).WithMessage("Празно ид в подредбата.");
    }
}

public class AttributeQueryValidator : AbstractValidator<AttributeQuery>
{
    public AttributeQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThan(0).WithMessage("Страницата започва от 1.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, 100).WithMessage("Размерът на страницата е между 1 и 100.");

        RuleFor(query => query.Search)
            .MaximumLength(256).WithMessage("Търсенето е твърде дълго.");

        RuleFor(query => query.Kind)
            .Must(vid => string.IsNullOrEmpty(vid)
                || Enum.TryParse<AttributeInputKind>(vid, true, out _))
            .WithMessage("Непознат вид атрибут.");

        RuleFor(query => query.Sort!)
            .Must(pole => AttributeSortFields.All.Contains(pole, StringComparer.Ordinal))
            .When(query => !string.IsNullOrWhiteSpace(query.Sort))
            .WithMessage("Непознато поле за подредба: "
                + string.Join(", ", AttributeSortFields.All));
    }
}

/// <summary>
/// Общите правила за атрибут. Видът и дължините се проверяват тук; СЪЧЕТАНИЯТА
/// (ос без списък, единица при текст, липсващ помощен текст) са в услугата, с
/// отделни кодове — панелът изключва невъзможното предварително, а кодът е
/// преградата отзад.
/// </summary>
internal static class AttributeFieldRules
{
    public static IRuleBuilderOptions<T, string> Vid<T>(IRuleBuilder<T, string> pravilo) =>
        pravilo
            .NotEmpty().WithMessage("Видът е задължителен.")
            .Must(vid => Enum.TryParse<AttributeInputKind>(vid, ignoreCase: true, out _))
            .WithMessage("Непознат вид атрибут. Възможните са: "
                + string.Join(", ", Enum.GetNames<AttributeInputKind>()));
}

public class AttributeCreateRequestValidator : AbstractValidator<AttributeCreateRequest>
{
    public AttributeCreateRequestValidator()
    {
        TaxonomyRules.Ime(RuleFor(request => request.Name));
        AttributeFieldRules.Vid(RuleFor(request => request.InputKind));

        RuleFor(request => request.Name)
            .Must(ime => Slug.Create(ime).Length > 0)
            .When(request => string.IsNullOrWhiteSpace(request.Slug)
                && !string.IsNullOrWhiteSpace(request.Name))
            .WithMessage("От това име не излиза адрес. Напиши адреса ръчно.");

        TaxonomyRules.Adres(RuleFor(request => request.Slug!))
            .When(request => !string.IsNullOrWhiteSpace(request.Slug));

        RuleFor(request => request.HelpText)
            .MaximumLength(512).WithMessage("Помощният текст е до 512 знака.");

        RuleFor(request => request.Unit)
            .MaximumLength(16).WithMessage("Единицата е до 16 знака.");
    }
}

public class AttributeUpdateRequestValidator : AbstractValidator<AttributeUpdateRequest>
{
    public AttributeUpdateRequestValidator()
    {
        TaxonomyRules.Ime(RuleFor(request => request.Name));
        AttributeFieldRules.Vid(RuleFor(request => request.InputKind));

        TaxonomyRules.Adres(RuleFor(request => request.Slug!))
            .When(request => !string.IsNullOrWhiteSpace(request.Slug));

        RuleFor(request => request.HelpText)
            .MaximumLength(512).WithMessage("Помощният текст е до 512 знака.");

        RuleFor(request => request.Unit)
            .MaximumLength(16).WithMessage("Единицата е до 16 знака.");

        RuleFor(request => request.SortOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Подредбата започва от 0.")
            .When(request => request.SortOrder.HasValue);
    }
}

/// <summary>
/// Мострата е `#RRGGBB`. Проверява се тук, защото е форма на едно поле:
/// колоната е `char(7)` и всичко друго би стигнало до базата като отрязан низ.
/// </summary>
internal static class SwatchRules
{
    public const string Shablon = "^#[0-9A-Fa-f]{6}$";

    public const string Saobshtenie = "Цветът е във вид #RRGGBB, например #141413.";
}

public class AttributeValueCreateRequestValidator : AbstractValidator<AttributeValueCreateRequest>
{
    public AttributeValueCreateRequestValidator()
    {
        TaxonomyRules.Ime(RuleFor(request => request.Name));

        RuleFor(request => request.Name)
            .Must(ime => Slug.Create(ime).Length > 0)
            .When(request => string.IsNullOrWhiteSpace(request.Slug)
                && !string.IsNullOrWhiteSpace(request.Name))
            .WithMessage("От това име не излиза адрес. Напиши адреса ръчно.");

        TaxonomyRules.Adres(RuleFor(request => request.Slug!))
            .When(request => !string.IsNullOrWhiteSpace(request.Slug));

        RuleFor(request => request.ShortLabel)
            .MaximumLength(16).WithMessage("Краткият надпис е до 16 знака: той стои върху бутон.");

        RuleFor(request => request.SwatchHex!)
            .Matches(SwatchRules.Shablon).WithMessage(SwatchRules.Saobshtenie)
            .When(request => !string.IsNullOrWhiteSpace(request.SwatchHex));

        RuleFor(request => request.SwatchHex2!)
            .Matches(SwatchRules.Shablon).WithMessage(SwatchRules.Saobshtenie)
            .When(request => !string.IsNullOrWhiteSpace(request.SwatchHex2));

        // Втори цвят без първи е безсмислен: градиентът започва от първия.
        RuleFor(request => request.SwatchHex2)
            .Must((request, _) => !string.IsNullOrWhiteSpace(request.SwatchHex))
            .When(request => !string.IsNullOrWhiteSpace(request.SwatchHex2))
            .WithMessage("Вторият цвят иска и първи: мострата е градиент от двата.");

        RuleFor(request => request.Description)
            .MaximumLength(AttributeValue.DescriptionMaxLength)
            .WithMessage(OpisanieSaobshtenie);
    }

    internal const string OpisanieSaobshtenie =
        "Описанието е до 1000 знака. То е за страницата на филтъра, не статия.";
}

public class AttributeValueUpdateRequestValidator : AbstractValidator<AttributeValueUpdateRequest>
{
    public AttributeValueUpdateRequestValidator()
    {
        TaxonomyRules.Ime(RuleFor(request => request.Name));

        TaxonomyRules.Adres(RuleFor(request => request.Slug!))
            .When(request => !string.IsNullOrWhiteSpace(request.Slug));

        RuleFor(request => request.ShortLabel)
            .MaximumLength(16).WithMessage("Краткият надпис е до 16 знака: той стои върху бутон.");

        RuleFor(request => request.SwatchHex!)
            .Matches(SwatchRules.Shablon).WithMessage(SwatchRules.Saobshtenie)
            .When(request => !string.IsNullOrWhiteSpace(request.SwatchHex));

        RuleFor(request => request.SwatchHex2!)
            .Matches(SwatchRules.Shablon).WithMessage(SwatchRules.Saobshtenie)
            .When(request => !string.IsNullOrWhiteSpace(request.SwatchHex2));

        RuleFor(request => request.SwatchHex2)
            .Must((request, _) => !string.IsNullOrWhiteSpace(request.SwatchHex))
            .When(request => !string.IsNullOrWhiteSpace(request.SwatchHex2))
            .WithMessage("Вторият цвят иска и първи: мострата е градиент от двата.");

        RuleFor(request => request.Description)
            .MaximumLength(AttributeValue.DescriptionMaxLength)
            .WithMessage(AttributeValueCreateRequestValidator.OpisanieSaobshtenie);

        RuleFor(request => request.SortOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Подредбата започва от 0.")
            .When(request => request.SortOrder.HasValue);
    }
}

public class AttributeValueReorderRequestValidator : AbstractValidator<AttributeValueReorderRequest>
{
    public AttributeValueReorderRequestValidator()
    {
        RuleFor(request => request.Ids).NotNull().WithMessage("Липсва списъкът с подредбата.");

        RuleForEach(request => request.Ids)
            .NotEqual(Guid.Empty).WithMessage("Празно ид в подредбата.");
    }
}

public class AttributeValueTableQueryValidator : AbstractValidator<AttributeValueTableQuery>
{
    public AttributeValueTableQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThan(0).WithMessage("Страницата започва от 1.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, CatalogLimits.RedoveNaStranicaVPanela)
            .WithMessage("Размерът на страницата е между 1 и "
                + $"{CatalogLimits.RedoveNaStranicaVPanela}.");

        RuleFor(query => query.Search)
            .MaximumLength(256).WithMessage("Търсенето е твърде дълго.");

        RuleFor(query => query.Sort!)
            .Must(pole => AttributeValueSortFields.All.Contains(pole, StringComparer.Ordinal))
            .When(query => !string.IsNullOrWhiteSpace(query.Sort))
            .WithMessage("Непознато поле за подредба: "
                + string.Join(", ", AttributeValueSortFields.All));
    }
}

public class AttributeValueBulkRequestValidator : AbstractValidator<AttributeValueBulkRequest>
{
    public AttributeValueBulkRequestValidator()
    {
        RuleFor(request => request.Action)
            .Must(deystvie => AttributeValueBulkActions.All.Contains(deystvie, StringComparer.Ordinal))
            .WithMessage("Непознато масово действие. Възможните са: "
                + string.Join(", ", AttributeValueBulkActions.All));

        RuleFor(request => request.Ids)
            .NotEmpty().WithMessage("Избери поне един термин.");

        RuleForEach(request => request.Ids)
            .NotEqual(Guid.Empty).WithMessage("Празно ид в избора.");
    }
}
