using FluentValidation;
using Pero.Domain.Catalog;
using Pero.Domain.Common;
using Pero.Domain.Stock;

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
        ProveriNaborite(this);
    }

    /// <summary>
    /// Наборите категории и марки (Р229). `null` значи „само основната“ и не
    /// се проверява; подаденият списък е пълният набор — празен е грешка, а
    /// основната трябва да е вътре, инак инвариантът „основната е сред
    /// връзките“ пада още на входа. Дубликатите не са грешка: услугата ги
    /// дедупликира, както при таговете.
    /// </summary>
    internal static void ProveriNaborite<T>(AbstractValidator<T> validator)
        where T : INabori
    {
        validator.RuleFor(request => request.CategoryIds)
            .Cascade(CascadeMode.Stop)
            .Must(spisak => spisak is null || spisak.Count > 0)
            .WithMessage("Избери поне една категория.")
            .Must((request, spisak) => spisak is null
                || request.CategoryId == Guid.Empty
                || spisak.Contains(request.CategoryId))
            .WithMessage("Основната категория трябва да е сред избраните.");

        validator.RuleFor(request => request.BrandIds)
            .Cascade(CascadeMode.Stop)
            .Must(spisak => spisak is null || spisak.Count > 0)
            .WithMessage("Избери поне една марка.")
            .Must((request, spisak) => spisak is null
                || request.BrandId == Guid.Empty
                || spisak.Contains(request.BrandId))
            .WithMessage("Основната марка трябва да е сред избраните.");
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
        ProductCreateRequestValidator.ProveriNaborite(this);

        When(request => request.Pricing is not null, ProveriCenata);
        When(request => request.Inventory is not null, ProveriInventara);
        When(request => request.Shipping is not null, ProveriDostavkata);
    }

    /// <summary>
    /// „Доставка“ (Р214), с плоски имена на полетата както при цената. Втори знак
    /// след запетаята е отказ, а не закръгляне: колоната би направила 16,55 на 16,6,
    /// без никой да е питан.
    /// </summary>
    private void ProveriDostavkata()
    {
        RuleFor(request => request.Shipping!.WeightGrams)
            .Must(teglo => teglo is not { } gramove
                || (gramove is >= 1 and <= CatalogLimits.TegloMaksimumGramove
                    && decimal.Truncate(gramove) == gramove))
            .WithMessage("Теглото е в грамове, цяло число от 1 до 999 999.")
            .OverridePropertyName(nameof(ProductShippingRequest.WeightGrams));

        RuleFor(request => request.Shipping!.LengthCm)
            .Must(VerenRazmer).WithMessage(GreshenRazmer)
            .OverridePropertyName(nameof(ProductShippingRequest.LengthCm));

        RuleFor(request => request.Shipping!.WidthCm)
            .Must(VerenRazmer).WithMessage(GreshenRazmer)
            .OverridePropertyName(nameof(ProductShippingRequest.WidthCm));

        RuleFor(request => request.Shipping!.HeightCm)
            .Must(VerenRazmer).WithMessage(GreshenRazmer)
            .OverridePropertyName(nameof(ProductShippingRequest.HeightCm));
    }

    private const string GreshenRazmer =
        "Размерът е в сантиметри, от 0,1 до 999,9, с до един знак след запетаята.";

    private static bool VerenRazmer(decimal? razmer) =>
        razmer is not { } santimetri
        || (santimetri is >= 0.1m and <= CatalogLimits.RazmerMaksimumSm
            && decimal.Round(santimetri, 1) == santimetri);

    /// <summary>
    /// „Инвентар“ (Р208), с плоски имена на полетата както при цената. Което не
    /// се ползва, не се и проверява: без следене количеството и причината, при
    /// следене статусът.
    /// </summary>
    private void ProveriInventara()
    {
        RuleFor(request => request.Inventory!.Sku)
            .Must(kod => Dalzhina(kod) <= ProductVariant.SkuMaxLength)
            .WithMessage($"Кодът е до {ProductVariant.SkuMaxLength} знака.")
            .OverridePropertyName(nameof(ProductInventoryRequest.Sku));

        RuleFor(request => request.Inventory!.Gtin)
            .Cascade(CascadeMode.Stop)
            .Must(gtin => Proveren(gtin) != GtinCheck.Length)
            .WithMessage("Баркодът е с 8, 12, 13 или 14 цифри. ISBN се пише с 13.")
            .Must(gtin => Proveren(gtin) != GtinCheck.CheckDigit)
            .WithMessage("Последната цифра не излиза. Провери баркода.")
            .OverridePropertyName(nameof(ProductInventoryRequest.Gtin));

        RuleFor(request => request.Inventory!.Mpn)
            .Must(nomer => Dalzhina(nomer) <= ProductVariant.MpnMaxLength)
            .WithMessage($"Номерът е до {ProductVariant.MpnMaxLength} знака.")
            .OverridePropertyName(nameof(ProductInventoryRequest.Mpn));

        When(request => request.Inventory!.TrackStock, () =>
        {
            RuleFor(request => request.Inventory!.OnShelf)
                .Must(broy => broy is null || StockLimits.VernoKolichestvo(broy.Value))
                .WithMessage(StockLimits.KolichestvoSaobshtenie)
                .OverridePropertyName(nameof(ProductInventoryRequest.OnShelf));

            RuleFor(request => request.Inventory!.Reason)
                .Must(prichina => Dalzhina(prichina) <= StockLimits.TekstDo)
                .WithMessage(StockLimits.TekstSaobshtenie)
                .OverridePropertyName(nameof(ProductInventoryRequest.Reason));
        }).Otherwise(() =>
            RuleFor(request => request.Inventory!.StockStatus)
                .Must(status => Enum.GetNames<StockStatus>().Contains(status, StringComparer.Ordinal))
                .WithMessage("Избери „В наличност“ или „Изчерпан“.")
                .OverridePropertyName(nameof(ProductInventoryRequest.StockStatus)));

        RuleFor(request => request.Inventory!.LowStockThreshold)
            .Must(prag => prag is null or >= 0)
            .WithMessage("Прагът е нула или повече.")
            .OverridePropertyName(nameof(ProductInventoryRequest.LowStockThreshold));

        RuleFor(request => request.Inventory!.ExpectedOn)
            .Must(VerniyatVek).WithMessage(GreshnaGodina)
            .OverridePropertyName(nameof(ProductInventoryRequest.ExpectedOn));
    }

    /// <summary>Мери се каквото ще се запише: без интервалите отпред и отзад.</summary>
    private static int Dalzhina(string? tekst) => tekst?.Trim().Length ?? 0;

    private static GtinCheck Proveren(string? napisano) =>
        Gtin.Izchisti(napisano) is { } gtin ? Gtin.Proveri(gtin) : GtinCheck.Ok;

    /// <summary>
    /// Цената от „Основни“ (Р201). Имената на грешките са без „Pricing.“: панелът
    /// прави малка само първата буква и иначе полето не би се намерило.
    ///
    /// Всяко правило спира на първата си грешка: под полето има място за една.
    /// </summary>
    private void ProveriCenata()
    {
        RuleFor(request => request.Pricing!.Price)
            .Cascade(CascadeMode.Stop)
            .Must(cena => cena > 0m)
            .WithMessage("Въведи редовна цена, по-голяма от нула.")
            .Must(SDveCifri).WithMessage(MnogoCifri)
            .OverridePropertyName(nameof(ProductPricingRequest.Price));

        RuleFor(request => request.Pricing!.SalePrice)
            .Cascade(CascadeMode.Stop)
            .Must((request, promo) => promo is not null
                || request.Pricing is { SaleFrom: null, SaleTo: null })
            .WithMessage("Въведи промоционална цена или изчисти датите.")
            .Must(promo => promo is null or > 0m)
            .WithMessage("Промоционалната цена трябва да е по-голяма от нула.")
            .Must(SDveCifri).WithMessage(MnogoCifri)

            // Без редовна цена няма с какво да се сравни: отказът е при нея.
            .Must((request, promo) => promo is null
                || request.Pricing!.Price is not > 0m
                || promo < request.Pricing.Price)
            .WithMessage("Промоционалната цена трябва да е по-ниска от редовната.")
            .OverridePropertyName(nameof(ProductPricingRequest.SalePrice));

        RuleFor(request => request.Pricing!.SaleFrom)
            .Must(VerniyatVek).WithMessage(GreshnaGodina)
            .OverridePropertyName(nameof(ProductPricingRequest.SaleFrom));

        RuleFor(request => request.Pricing!.SaleTo)
            .Cascade(CascadeMode.Stop)
            .Must(VerniyatVek).WithMessage(GreshnaGodina)
            .Must((request, kray) => !VerniyatVek(request.Pricing!.SaleFrom)
                || kray is null
                || request.Pricing.SaleFrom is not { } nachalo
                || kray >= nachalo)
            .WithMessage("Краят е преди началото.")
            .OverridePropertyName(nameof(ProductPricingRequest.SaleTo));
    }

    private const string MnogoCifri = "Цената е с най-много две цифри след запетаята.";

    private const string GreshnaGodina = "Провери годината.";

    /// <summary>Базата пази стотинки: третата цифра би се закръглила мълчаливо.</summary>
    private static bool SDveCifri(decimal? cena) =>
        cena is not { } suma || decimal.Round(suma, 2) == suma;

    /// <summary>„27“ в полето за година пристига като 0027.</summary>
    private static bool VerniyatVek(DateOnly? data) => data is null or { Year: >= 2020 and <= 2100 };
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

/// <summary>
/// Смяната на статус от лентата (Р224). Целите са точно четирите на менюто:
/// „Скрит“, „Изчерпан“ и кошчето си имат свои пътища (`/unpublish`,
/// изтриването, `/trash`) и оттук са забранени, за да не се появи втори път
/// към същото състояние с други правила.
/// </summary>
public class ProductStatusChangeRequestValidator : AbstractValidator<ProductStatusChangeRequest>
{
    private static readonly string[] Pozvoleni =
    [
        nameof(ProductStatus.Draft),
        nameof(ProductStatus.PendingReview),
        nameof(ProductStatus.Published),
        nameof(ProductStatus.Scheduled),
    ];

    public ProductStatusChangeRequestValidator()
    {
        RuleFor(request => request.Status)
            .Must(status => Pozvoleni.Contains(status, StringComparer.Ordinal))
            .WithMessage("Статусът е „Чернова“, „Очакваща преглед“, „Публична“ или „Насрочен“.");

        // Датата върви точно със `Scheduled`: без нея насрочването няма час, а
        // с друга цел тя е или забравена промяна, или грешка.
        RuleFor(request => request.ScheduledFor)
            .NotNull().WithMessage("Насрочването иска дата и час.")
            .When(request => request.Status == nameof(ProductStatus.Scheduled));

        RuleFor(request => request.ScheduledFor)
            .Null().WithMessage("Дата се праща само при насрочване.")
            .When(request => request.Status != nameof(ProductStatus.Scheduled));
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
