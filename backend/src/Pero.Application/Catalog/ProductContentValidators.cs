using System.Linq.Expressions;
using FluentValidation;
using Pero.Domain.Catalog;

namespace Pero.Application.Catalog;

public class ProductImagesRequestValidator : AbstractValidator<ProductImagesRequest>
{
    public ProductImagesRequestValidator()
    {
        RuleFor(request => request.Images).NotNull();

        RuleForEach(request => request.Images)
            .Must(red => red.MediaAssetId != Guid.Empty)
            .WithMessage("Празно ид на снимка.");

        RuleForEach(request => request.Images)
            .Must(red => red.AltText == null || red.AltText.Length <= 300)
            .WithMessage("Alt текстът е най-много 300 знака.");

        // Ролята се подава като низ, защото тя пътува и към панела като низ.
        // Непозната роля е грешка по поле, не тихо празно: редактор, който е
        // написал „main“ с грешка, трябва да го види.
        RuleForEach(request => request.Images)
            .Must(red => string.IsNullOrEmpty(red.Role)
                || Enum.TryParse<ProductImageRole>(red.Role, ignoreCase: true, out _))
            .WithMessage("Непозната роля на снимка.");

        RuleFor(request => request.Images)
            .Must(snimki => snimki == null || snimki
                .Select(red => red.MediaAssetId)
                .Distinct()
                .Count() == snimki.Count)
            .WithMessage("Една и съща снимка е сложена два пъти в галерията.");

        // Главната снимка е една: тя отива в решетката на каталога и в
        // резултатите на търсачката. Две главни значат, че „главната“ зависи
        // от това кой ред е прочетен пръв.
        RuleFor(request => request.Images)
            .Must(snimki => snimki == null || snimki.Count(red =>
                string.Equals(red.Role, nameof(ProductImageRole.Main), StringComparison.OrdinalIgnoreCase)) <= 1)
            .WithMessage("Само една снимка може да е главна.");
    }
}

/// <summary>
/// По стила на галерията, без ролята и alt текста: кадърът ги няма. Дали
/// файлът съществува и е снимка, проверява услугата — валидаторът не пита
/// базата.
/// </summary>
public class ProductSpinImagesRequestValidator : AbstractValidator<ProductSpinImagesRequest>
{
    public ProductSpinImagesRequestValidator()
    {
        RuleFor(request => request.Images).NotNull();

        RuleForEach(request => request.Images)
            .Must(red => red.MediaAssetId != Guid.Empty)
            .WithMessage("Празно ид на кадър.");

        // Един и същ файл два пъти би дал два еднакви кадъра един до друг:
        // въртенето „засича“ на това място, без някъде да се е оплакало.
        RuleFor(request => request.Images)
            .Must(kadri => kadri == null || kadri
                .Select(red => red.MediaAssetId)
                .Distinct()
                .Count() == kadri.Count)
            .WithMessage("Един и същ кадър е сложен два пъти в 360° галерията.");
    }
}

public class ProductSpecsRequestValidator : AbstractValidator<ProductSpecsRequest>
{
    public ProductSpecsRequestValidator()
    {
        RuleFor(request => request.Specs).NotNull();

        RuleForEach(request => request.Specs)
            .Must(red => red.AttributeId != Guid.Empty)
            .WithMessage("Празно ид на атрибут.");

        // Точно едната стойност (Р43): ред с двете празни е спецификация без
        // стойност, ред с двете попълнени — с две.
        RuleForEach(request => request.Specs)
            .Must(red => (red.AttributeValueId is null)
                != string.IsNullOrWhiteSpace(red.RawValue))
            .WithMessage("Всеки ред иска точно едно: стойност от речника или текст.");

        RuleForEach(request => request.Specs)
            .Must(red => red.RawValue == null || red.RawValue.Length <= 400)
            .WithMessage("Стойността е най-много 400 знака.");

        RuleFor(request => request.Specs)
            .Must(svoystva => svoystva == null || svoystva
                .Select(red => (red.AttributeId, red.AttributeValueId))
                .Distinct()
                .Count() == svoystva.Count)
            .WithMessage("Един и същ атрибут със същата стойност е подаден два пъти.");
    }
}

public class ProductCompatibilityRequestValidator : AbstractValidator<ProductCompatibilityRequest>
{
    public ProductCompatibilityRequestValidator()
    {
        RuleFor(request => request.FitsOn).NotNull();
        RuleFor(request => request.Consumables).NotNull();

        RuleForEach(request => request.FitsOn)
            .NotEqual(Guid.Empty).WithMessage("Празно ид в списъка „пасва на“.");

        RuleForEach(request => request.Consumables)
            .NotEqual(Guid.Empty).WithMessage("Празно ид в списъка с консумативи.");

        RuleFor(request => request.FitsOn)
            .Must(idta => idta == null || idta.Distinct().Count() == idta.Count)
            .WithMessage("Един и същ продукт е посочен два пъти.");

        RuleFor(request => request.Consumables)
            .Must(idta => idta == null || idta.Distinct().Count() == idta.Count)
            .WithMessage("Един и същ продукт е посочен два пъти.");
    }
}

/// <summary>
/// Едно ид в двата списъка е законно (Р212), затова всеки се проверява сам за себе си.
/// </summary>
public class ProductLinksRequestValidator : AbstractValidator<ProductLinksRequest>
{
    public ProductLinksRequestValidator()
    {
        ProveriSpisaka(request => request.Upsells);
        ProveriSpisaka(request => request.Complements);
    }

    private void ProveriSpisaka(Expression<Func<ProductLinksRequest, IReadOnlyList<Guid>>> spisak) =>
        RuleFor(spisak)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(idta => !idta.Contains(Guid.Empty)).WithMessage("Празно ид в списъка.")
            .Must(idta => idta.Distinct().Count() == idta.Count)
            .WithMessage("Един и същ продукт е посочен два пъти.");
}

/// <summary>
/// Границите са в <see cref="VariantGroupRules"/> и услугата пита същите
/// функции: сбъркани само на едното място, се виждат чак при собственика.
/// Дали списъкът съдържа самия продукт, проверява услугата — валидаторът не
/// знае ид-то от адреса.
/// </summary>
public class ProductVariationsRequestValidator : AbstractValidator<ProductVariationsRequest>
{
    public ProductVariationsRequestValidator()
    {
        RuleFor(request => request.MemberIds)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(idta => idta.Count > 0).WithMessage("Списъкът е празен.")
            .Must(idta => !idta.Contains(Guid.Empty)).WithMessage("Празно ид в списъка.")
            .Must(VariantGroupRules.BezDubli)
            .WithMessage("Един и същ продукт е посочен два пъти.")
            .Must(idta => VariantGroupRules.VPredelaNaGrupata(idta.Count))
            .WithMessage("До 20 продукта в група вариации.");
    }
}
