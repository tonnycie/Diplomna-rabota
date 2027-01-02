using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Blog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Публикациите в панела (задача „Блог“, 2.1). Политиката е `Content`:
/// администратор и редактор; управителят получава 403 нарочно (решение 2).
/// </summary>
[Authorize(Policy = Policies.Content)]
public class BlogPostsController : ApiControllerBase
{
    private readonly IBlogPostService _publikacii;

    public BlogPostsController(IBlogPostService publikacii)
    {
        _publikacii = publikacii;
    }

    [HttpGet("api/blog/posts")]
    public async Task<IActionResult> Search([FromQuery] BlogPostQuery query, CancellationToken cancellationToken) =>
        Ok(await _publikacii.SearchAsync(query, cancellationToken));

    [HttpGet("api/blog/posts/counts")]
    public async Task<IActionResult> Counts(CancellationToken cancellationToken) =>
        Ok(await _publikacii.CountsAsync(cancellationToken));

    [HttpGet("api/blog/posts/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _publikacii.GetAsync(id, cancellationToken));

    [HttpPost("api/blog/posts")]
    public async Task<IActionResult> Create(BlogPostCreateRequest request, CancellationToken cancellationToken)
    {
        var rezultat = await _publikacii.CreateAsync(request, cancellationToken);

        return rezultat.Succeeded
            ? CreatedAtAction(nameof(Get), new { id = rezultat.Value!.Id }, rezultat.Value)
            : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
    }

    [HttpPut("api/blog/posts/{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        BlogPostUpdateRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _publikacii.UpdateAsync(id, request, cancellationToken));

    [HttpPost("api/blog/posts/{id:guid}/status")]
    public async Task<IActionResult> SetStatus(
        Guid id,
        BlogPostStatusRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _publikacii.SetStatusAsync(id, request, cancellationToken));

    /// <summary>Трите масови действия пращат една заявка (Р174); редът праща списък с едно ид.</summary>
    [HttpPost("api/blog/posts/trash")]
    public async Task<IActionResult> Trash(BlogIdsRequest request, CancellationToken cancellationToken) =>
        Ok(await _publikacii.TrashAsync(request, cancellationToken));

    [HttpPost("api/blog/posts/restore")]
    public async Task<IActionResult> Restore(BlogIdsRequest request, CancellationToken cancellationToken) =>
        Ok(await _publikacii.RestoreAsync(request, cancellationToken));

    [HttpPost("api/blog/posts/delete")]
    public async Task<IActionResult> Delete(BlogIdsRequest request, CancellationToken cancellationToken) =>
        Ok(await _publikacii.DeleteAsync(request, cancellationToken));

    /// <summary>Авторите за падащото меню. Без имейл: редакторът не вижда „Потребители“.</summary>
    [HttpGet("api/blog/authors")]
    public async Task<IActionResult> Authors(CancellationToken cancellationToken) =>
        Ok(await _publikacii.AuthorsAsync(cancellationToken));

    /// <summary>Картичките на блока „Продукт“: цена и видимост към днес (решение 7).</summary>
    [HttpGet("api/blog/product-cards")]
    public async Task<IActionResult> ProductCards([FromQuery] Guid[] ids, CancellationToken cancellationToken) =>
        Ok(await _publikacii.ProductCardsAsync(ids, cancellationToken));

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
}
