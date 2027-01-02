using FluentValidation;
using Pero.Domain.Blog;

namespace Pero.Application.Blog;

/// <summary>
/// Формата на заявките. Отказ, който панелът чете по код (зает адрес, непознат
/// автор), идва от услугата, не оттук: `ValidationFilter` губи кода.
/// </summary>
internal static class BlogRules
{
    /// <summary>Таванът на избора в едно масово действие.</summary>
    public const int NayMnogoIdta = 200;

    public static void Adres<T>(IRuleBuilder<T, string?> pravilo) =>
        pravilo
            .MaximumLength(BlogLimits.SlugMax)
            .WithMessage($"Краткото име е до {BlogLimits.SlugMax} знака.")
            .Must(adres => string.IsNullOrWhiteSpace(adres) || Domain.Common.Slug.Create(adres).Length > 0)
            .WithMessage("В краткото име трябва да има поне една буква или цифра.");

    /// <summary>Празно кратко име значи „от заглавието“: от „!!!“ не излиза адрес.</summary>
    public static bool IzlizaAdres(string? napisan, string? ime) =>
        !string.IsNullOrWhiteSpace(napisan) || Domain.Common.Slug.Create(ime).Length > 0;
}

public class BlogPostQueryValidator : AbstractValidator<BlogPostQuery>
{
    public BlogPostQueryValidator()
    {
        RuleFor(query => query.Status)
            .Must(status => string.IsNullOrEmpty(status) || BlogPostStatuses.All.Contains(status, StringComparer.Ordinal))
            .WithMessage("Непознат статус.");

        RuleFor(query => query.Search).MaximumLength(200).WithMessage("Търсенето е до 200 знака.");
        RuleFor(query => query.Page).GreaterThan(0).WithMessage("Страницата започва от 1.");
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100).WithMessage("На страница са от 1 до 100.");
    }
}

public class BlogPostCreateRequestValidator : AbstractValidator<BlogPostCreateRequest>
{
    public BlogPostCreateRequestValidator()
    {
        BlogPostPravila.Obshti(this, request => request.Title, request => request.Slug,
            request => request.ContentHtml, request => request.CategoryIds, request => request.TagIds);
        BlogPostPravila.Shablon(RuleFor(request => request.Template));
    }
}

public class BlogPostUpdateRequestValidator : AbstractValidator<BlogPostUpdateRequest>
{
    public BlogPostUpdateRequestValidator()
    {
        BlogPostPravila.Obshti(this, request => request.Title, request => request.Slug,
            request => request.ContentHtml, request => request.CategoryIds, request => request.TagIds);
        BlogPostPravila.Shablon(RuleFor(request => request.Template));
    }
}

/// <summary>Общото на създаването и промяната: едно място за таваните.</summary>
internal static class BlogPostPravila
{
    /// <summary>
    /// Шаблонът (Етап 3): липсващ е позволен — при създаване е „Стандартен“, при
    /// промяна не се сменя; непознат (и число) — 400 по поле `template`.
    /// </summary>
    public static void Shablon<T>(IRuleBuilder<T, string?> pravilo) =>
        pravilo
            .Must(ime => ime is null || BlogTemplates.Razberi(ime) is not null)
            .WithMessage("Непознат шаблон: избери „Стандартен“ или „Широк“.");

    public static void Obshti<T>(
        AbstractValidator<T> validator,
        System.Linq.Expressions.Expression<Func<T, string>> zaglavie,
        System.Linq.Expressions.Expression<Func<T, string?>> adres,
        System.Linq.Expressions.Expression<Func<T, string?>> tekst,
        System.Linq.Expressions.Expression<Func<T, IReadOnlyList<Guid>?>> kategorii,
        System.Linq.Expressions.Expression<Func<T, IReadOnlyList<Guid>?>> etiketi)
    {
        var chetiZaglavie = zaglavie.Compile();

        validator.RuleFor(zaglavie)
            .Must(ime => !string.IsNullOrWhiteSpace(ime)).WithMessage("Напиши заглавие.")
            .MaximumLength(BlogLimits.TitleMax).WithMessage($"Заглавието е до {BlogLimits.TitleMax} знака.");

        BlogRules.Adres(validator.RuleFor(adres));

        // „400 по поле slug“ (2.1): заглавие, от което не излиза адрес, без
        // написано кратко име.
        validator.RuleFor(adres)
            .Must((zayavka, napisan) => BlogRules.IzlizaAdres(napisan, chetiZaglavie(zayavka)))
            .When(zayavka => !string.IsNullOrWhiteSpace(chetiZaglavie(zayavka)))
            .WithMessage("От това заглавие не излиза адрес. Напиши краткото име ръчно.");

        validator.RuleFor(tekst)
            .MaximumLength(BlogLimits.ContentMax)
            .WithMessage($"Текстът е до {BlogLimits.ContentMax:N0} знака.");

        validator.RuleFor(kategorii)
            .Must(spisak => spisak is null || spisak.Count <= 100).WithMessage("Избрани са твърде много категории.");

        validator.RuleFor(etiketi)
            .Must(spisak => spisak is null || spisak.Count <= 100).WithMessage("Избрани са твърде много етикети.");
    }
}

public class BlogPostStatusRequestValidator : AbstractValidator<BlogPostStatusRequest>
{
    public BlogPostStatusRequestValidator()
    {
        RuleFor(request => request.Status)
            .NotEmpty().WithMessage("Избери статус.");
    }
}

public class BlogIdsRequestValidator : AbstractValidator<BlogIdsRequest>
{
    public BlogIdsRequestValidator()
    {
        RuleFor(request => request.Ids)
            .NotNull().WithMessage("Избери поне един ред.")
            .Must(idta => idta is { Count: > 0 }).WithMessage("Избери поне един ред.")
            .Must(idta => idta is null || idta.Distinct().Count() <= BlogRules.NayMnogoIdta)
            .WithMessage($"Наведнъж се избират до {BlogRules.NayMnogoIdta} реда.");
    }
}

public class BlogCategoryRequestValidator : AbstractValidator<BlogCategoryRequest>
{
    public BlogCategoryRequestValidator()
    {
        BlogTermPravila.Obshti(this, request => request.Name, request => request.Slug, request => request.Description);
    }
}

public class BlogTagRequestValidator : AbstractValidator<BlogTagRequest>
{
    public BlogTagRequestValidator()
    {
        BlogTermPravila.Obshti(this, request => request.Name, request => request.Slug, request => request.Description);
    }
}

public class BlogTagQueryValidator : AbstractValidator<BlogTagQuery>
{
    public BlogTagQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(200).WithMessage("Търсенето е до 200 знака.");
        RuleFor(query => query.Page).GreaterThan(0).WithMessage("Страницата започва от 1.");
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100).WithMessage("На страница са от 1 до 100.");
    }
}

internal static class BlogTermPravila
{
    public static void Obshti<T>(
        AbstractValidator<T> validator,
        System.Linq.Expressions.Expression<Func<T, string>> ime,
        System.Linq.Expressions.Expression<Func<T, string?>> adres,
        System.Linq.Expressions.Expression<Func<T, string?>> opisanie)
    {
        var chetiIme = ime.Compile();

        validator.RuleFor(ime)
            .Must(stoynost => !string.IsNullOrWhiteSpace(stoynost)).WithMessage("Напиши име.")
            .MaximumLength(BlogLimits.TermNameMax).WithMessage($"Името е до {BlogLimits.TermNameMax} знака.");

        BlogRules.Adres(validator.RuleFor(adres));

        validator.RuleFor(adres)
            .Must((zayavka, napisan) => BlogRules.IzlizaAdres(napisan, chetiIme(zayavka)))
            .When(zayavka => !string.IsNullOrWhiteSpace(chetiIme(zayavka)))
            .WithMessage("От това име не излиза адрес. Напиши краткото име ръчно.");

        validator.RuleFor(opisanie)
            .MaximumLength(BlogLimits.TermDescriptionMax)
            .WithMessage($"Описанието е до {BlogLimits.TermDescriptionMax} знака.");
    }
}

/// <summary>`GET /api/blog/comments` — като списъците на публикациите и етикетите.</summary>
public class BlogCommentQueryValidator : AbstractValidator<BlogCommentQuery>
{
    public BlogCommentQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(200).WithMessage("Търсенето е до 200 знака.");
        RuleFor(query => query.Page).GreaterThan(0).WithMessage("Страницата започва от 1.");
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100).WithMessage("На страница са от 1 до 100.");
    }
}

/// <summary>Масовата смяна на коментари: като другите масови действия — от 1 до 200 реда.</summary>
public class BlogCommentStatusRequestValidator : AbstractValidator<BlogCommentStatusRequest>
{
    public BlogCommentStatusRequestValidator()
    {
        RuleFor(request => request.Ids)
            .NotNull().WithMessage("Избери поне един ред.")
            .Must(idta => idta is { Count: > 0 }).WithMessage("Избери поне един ред.")
            .Must(idta => idta is null || idta.Distinct().Count() <= BlogRules.NayMnogoIdta)
            .WithMessage($"Наведнъж се избират до {BlogRules.NayMnogoIdta} реда.");
    }
}
