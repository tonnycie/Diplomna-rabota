using FluentValidation;
using Pero.Domain.Catalog;
using Pero.Domain.Common;

namespace Pero.Application.Catalog;

public class ProductCreateRequestValidator : AbstractValidator<ProductCreateRequest>
{
    public ProductCreateRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Името е задължително.")
            .MaximumLength(300);

        RuleFor(request => request.Slug).MaximumLength(300);

        RuleFor(request => request.Kind)
            .NotEmpty().WithMessage("Видът на продукта е задължителен.")
            .Must(vid => Enum.TryParse<ProductKind>(vid, ignoreCase: true, out _))
            .WithMessage("Непознат вид продукт.");

        RuleFor(request => request.CategoryId)
            .NotEqual(Guid.Empty).WithMessage("Основната категория е задължителна.");

        RuleFor(request => request.BrandId)
            .NotEqual(Guid.Empty).WithMessage("Марката е задължителна.");

        ProveriKratkoto(RuleFor(request => request.ShortDescription));
        RuleFor(request => request.MetaTitle).MaximumLength(200);
        RuleFor(request => request.MetaDescription).MaximumLength(400);
        RuleFor(request => request.ManufacturerName).MaximumLength(300);
        RuleFor(request => request.ManufacturerAddress).MaximumLength(300);
        RuleFor(request => request.EuResponsibleName).MaximumLength(300);
        RuleFor(request => request.EuResponsibleAddress).MaximumLength(300);
        RuleFor(request => request.SafetyWarnings).MaximumLength(2000);

        RuleFor(request => request.Sku).MaximumLength(64);

        RuleFor(request => request.Price)
            .GreaterThanOrEqualTo(0m).WithMessage("Цената не може да е отрицателна.");

        RuleFor(request => request.Stock)
            .GreaterThanOrEqualTo(0).WithMessage("Наличността не може да е отрицателна.");

        ProveriGravirane(this);
    }

    /// <summary>
    /// Таванът е върху онова, което ще се види (Р198): човекът вижда думи, не
    /// етикети, и не може да се съобрази с число, което зависи от удебеляването.
    /// </summary>
    internal static void ProveriKratkoto<T>(IRuleBuilder<T, string?> pravilo) =>
        pravilo
            .Must(html => HtmlText.Plain(HtmlSanitizer.Clean(html)).Length
                <= Product.ShortDescriptionMaxLength)
            .WithMessage(
                $"Краткото описание е до {Product.ShortDescriptionMaxLength} знака, "
                + "без да се брои форматирането.");

    /// <summary>
    /// Правилата за гравирането. Същото съображение като при мерната единица
    /// на атрибут: поле, пълно при изключена отметка, е или забравена
    /// промяна, или грешка — и в двата случая се показва на витрината.
    /// </summary>
    internal static void ProveriGravirane<T>(AbstractValidator<T> validator)
        where T : IGravirane
    {
        validator.RuleFor(request => request.EngravingMaxChars)
            .NotNull().WithMessage("Лимитът на знаците е задължителен при гравиране.")
            .InclusiveBetween(1, 200)
            .When(request => request.EngravingAllowed);

        validator.RuleFor(request => request.EngravingPrice)
            .NotNull().WithMessage("Цената на гравирането е задължителна (нула значи безплатно).")
            .GreaterThanOrEqualTo(0m)
            .When(request => request.EngravingAllowed);

        validator.RuleFor(request => request.EngravingExtraDays)
            .InclusiveBetween(0, 90)
            .When(request => request.EngravingAllowed && request.EngravingExtraDays != null);

        validator.RuleFor(request => request)
            .Must(request => request.EngravingMaxChars is null
                && request.EngravingPrice is null
                && request.EngravingExtraDays is null)
            .WithName("engraving")
            .WithMessage("Полетата за гравиране се пълнят само когато гравирането е включено.")
            .When(request => !request.EngravingAllowed);
    }
}

public class ProductUpdateRequestValidator : AbstractValidator<ProductUpdateRequest>
{
    public ProductUpdateRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Името е задължително.")
            .MaximumLength(300);

        RuleFor(request => request.Slug).MaximumLength(300);

        RuleFor(request => request.Kind)
            .NotEmpty().WithMessage("Видът на продукта е задължителен.")
            .Must(vid => Enum.TryParse<ProductKind>(vid, ignoreCase: true, out _))
            .WithMessage("Непознат вид продукт.");

        RuleFor(request => request.CategoryId)
            .NotEqual(Guid.Empty).WithMessage("Основната категория е задължителна.");

        RuleFor(request => request.BrandId)
            .NotEqual(Guid.Empty).WithMessage("Марката е задължителна.");

        ProductCreateRequestValidator.ProveriKratkoto(RuleFor(request => request.ShortDescription));
        RuleFor(request => request.MetaTitle).MaximumLength(200);
        RuleFor(request => request.MetaDescription).MaximumLength(400);
        RuleFor(request => request.ManufacturerName).MaximumLength(300);
        RuleFor(request => request.ManufacturerAddress).MaximumLength(300);
        RuleFor(request => request.EuResponsibleName).MaximumLength(300);
        RuleFor(request => request.EuResponsibleAddress).MaximumLength(300);
        RuleFor(request => request.SafetyWarnings).MaximumLength(2000);

        RuleFor(request => request.SortOrder)
            .GreaterThanOrEqualTo(0)
            .When(request => request.SortOrder != null);

        ProductCreateRequestValidator.ProveriGravirane(this);
    }
}

public class ProductTrashRequestValidator : AbstractValidator<ProductTrashRequest>
{
    public ProductTrashRequestValidator()
    {
        // Таванът е колкото една страница на таблицата: повече редове от нея
        // не могат да се отметнат. Повторените се броят веднъж, както и при
        // самото преместване.
        RuleFor(request => request.Ids)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Избери поне един продукт.")
            .Must(ida => ida.Distinct().Count() <= CatalogLimits.RedoveNaStranicaVPanela)
            .WithMessage(
                $"Наведнъж се местят най-много {CatalogLimits.RedoveNaStranicaVPanela} продукта.");
    }
}

public class ProductQueryValidator : AbstractValidator<ProductQuery>
{
    public ProductQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThanOrEqualTo(1).WithMessage("Страницата започва от 1.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, CatalogLimits.RedoveNaStranicaVPanela)
            .WithMessage($"Големината на страницата е между 1 и {CatalogLimits.RedoveNaStranicaVPanela}.");

        // Непознато поле за подредба получава отказ, не тиха подредба по
        // подразбиране: инак панелът праща „price_desc“, нищо не се случва и
        // никой не научава защо.
        RuleFor(query => query.Sort)
            .Must(pole => ProductSortFields.Vsichki.Contains(pole))
            .When(query => !string.IsNullOrWhiteSpace(query.Sort))
            .WithMessage("По това поле не се подрежда: "
                + string.Join(" · ", ProductSortFields.Vsichki));

        RuleFor(query => query.Kind)
            .Must(vid => Enum.TryParse<ProductKind>(vid, ignoreCase: true, out _))
            .When(query => !string.IsNullOrWhiteSpace(query.Kind))
            .WithMessage("Непознат вид продукт.");

        RuleFor(query => query.Status)
            .Must(sastoyanie => Enum.TryParse<ProductStatus>(sastoyanie, ignoreCase: true, out _))
            .When(query => !string.IsNullOrWhiteSpace(query.Status))
            .WithMessage("Непознато състояние.");
    }
}
