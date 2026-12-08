using FluentValidation;
using Pero.Domain.Common;

namespace Pero.Application.Catalog;

public class CategoryCreateRequestValidator : AbstractValidator<CategoryCreateRequest>
{
    public CategoryCreateRequestValidator()
    {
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
