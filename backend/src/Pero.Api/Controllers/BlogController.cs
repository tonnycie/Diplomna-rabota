using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pero.Application.Blog;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Блогът в магазина (5.1): четенето е без вход, коментарът — с вход (6.1).
/// Отделно от `/api/blog/posts`, което е на панела: там са ид-тата на автора и
/// състоянията, тук — само каквото се чете. `[AllowAnonymous]` е на всяко
/// действие, не на класа: на класа би надвил `[Authorize]` на коментара.
/// </summary>
[Route("api/blog")]
public class BlogController : ApiControllerBase
{
    private readonly IBlogArticleService _blog;
    private readonly IBlogCommentService _komentari;

    public BlogController(IBlogArticleService blog, IBlogCommentService komentari)
    {
        _blog = blog;
        _komentari = komentari;
    }

    [HttpGet("articles")]
    [AllowAnonymous]
    public async Task<IActionResult> Articles([FromQuery] BlogArticleQuery query, CancellationToken cancellationToken)
    {
        var rezultat = await _blog.ListAsync(query, cancellationToken);

        return rezultat.Succeeded
            ? Ok(rezultat.Value)
            : Fail(StatusCodes.Status400BadRequest, rezultat.Code, rezultat.Error);
    }

    [HttpGet("sidebar")]
    [AllowAnonymous]
    public async Task<IActionResult> Sidebar(CancellationToken cancellationToken) =>
        Ok(await _blog.SidebarAsync(cancellationToken));

    /// <summary>
    /// Свалената статия е 410, не 404 — като продукта (Р41, Р79): беше тук и
    /// няма да се върне. Витрината рисува страницата с връзка към блога.
    /// </summary>
    [HttpGet("articles/{slug}")]
    [AllowAnonymous]
    public async Task<IActionResult> Article(string slug, CancellationToken cancellationToken)
    {
        var rezultat = await _blog.PageAsync(slug, cancellationToken);

        if (rezultat.Succeeded)
        {
            return Ok(rezultat.Value);
        }

        var sastoyanie = rezultat.Code == "blog.article_withdrawn"
            ? StatusCodes.Status410Gone
            : StatusCodes.Status404NotFound;

        return Fail(sastoyanie, rezultat.Code, rezultat.Error);
    }

    // --- Коментарите (6.1) ----------------------------------------------------

    /// <summary>Само одобрените, по 20 горни; отговорите са вътре.</summary>
    [HttpGet("articles/{slug}/comments")]
    [AllowAnonymous]
    public async Task<IActionResult> Comments(string slug, [FromQuery] int page, CancellationToken cancellationToken)
    {
        var rezultat = await _komentari.ListAsync(slug, page, cancellationToken);

        return rezultat.Succeeded ? Ok(rezultat.Value) : Otkaz(rezultat.Code, rezultat.Error);
    }

    /// <summary>
    /// Нов коментар: само с вход (решение 12) и с лимит по адрес (5 на 10 минути).
    /// Отговорът е 201 с „Pending“ — всеки чака преглед, и на служител.
    /// </summary>
    [HttpPost("articles/{slug}/comments")]
    [Authorize]
    [EnableRateLimiting(RateLimits.Comment)]
    public async Task<IActionResult> Comment(
        string slug,
        BlogCommentCreateRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _komentari.CreateAsync(slug, request, cancellationToken);

        return rezultat.Succeeded
            ? StatusCode(StatusCodes.Status201Created, rezultat.Value)
            : Otkaz(rezultat.Code, rezultat.Error);
    }

    /// <summary>
    /// Кодовете на коментара и статусите им. Отказът за име и за текст носи и
    /// полето си (`errors.name`, `errors.body`): витрината го показва под полето.
    /// </summary>
    private ObjectResult Otkaz(string? kod, string? tekst)
    {
        var (sastoyanie, pole) = kod switch
        {
            "blog.article_withdrawn" => (StatusCodes.Status410Gone, null),
            "blog.article_not_found" => (StatusCodes.Status404NotFound, null),
            "auth.required" => (StatusCodes.Status401Unauthorized, null),
            "blog_comment.closed" or "blog_comment.duplicate" => (StatusCodes.Status409Conflict, null),
            "blog_comment.name_required" => (StatusCodes.Status400BadRequest, "name"),
            "blog_comment.body_invalid" => (StatusCodes.Status400BadRequest, "body"),
            "blog_comment.parent_invalid" => (StatusCodes.Status400BadRequest, "parentId"),
            _ => (StatusCodes.Status400BadRequest, (string?)null),
        };

        var otgovor = Fail(sastoyanie, kod, tekst);

        if (pole is not null && otgovor.Value is ProblemDetails problem)
        {
            problem.Extensions["errors"] = new Dictionary<string, string[]> { [pole] = [tekst ?? string.Empty] };
        }

        return otgovor;
    }
}
