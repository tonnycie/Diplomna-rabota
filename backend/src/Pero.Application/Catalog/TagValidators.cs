using FluentValidation;
using Pero.Domain.Catalog;
using Pero.Domain.Common;

namespace Pero.Application.Catalog;

public class TagQueryValidator : AbstractValidator<TagQuery>
{
    public TagQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThan(0).WithMessage("Страницата започва от 1.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, CatalogLimits.RedoveNaStranicaVPanela)
            .WithMessage($"Размерът на страницата е между 1 и {CatalogLimits.RedoveNaStranicaVPanela}.");

        RuleFor(query => query.Search)
            .MaximumLength(256).WithMessage("Търсенето е твърде дълго.");

        RuleFor(query => query.Kind)
            .Must(vid => string.IsNullOrEmpty(vid) || Enum.TryParse<TagKind>(vid, true, out _))
            .WithMessage("Непознат вид таг.");

        RuleFor(query => query.Sort!)
            .Must(pole => TagSortFields.All.Contains(pole, StringComparer.Ordinal))
            .When(query => !string.IsNullOrWhiteSpace(query.Sort))
            .WithMessage("Непознато поле за подредба: " + string.Join(", ", TagSortFields.All));
    }
}

public class TagCreateRequestValidator : AbstractValidator<TagCreateRequest>
{
    public TagCreateRequestValidator()
    {
        TaxonomyRules.Vid(RuleFor(request => request.Kind));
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

public class TagUpdateRequestValidator : AbstractValidator<TagUpdateRequest>
{
    public TagUpdateRequestValidator()
    {
        TaxonomyRules.Vid(RuleFor(request => request.Kind));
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
