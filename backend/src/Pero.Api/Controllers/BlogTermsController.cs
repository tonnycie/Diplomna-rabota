using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Blog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Категориите и етикетите на блога (2.2) — отделни от продуктовите
/// (решение 3). Изтриването винаги минава, с отчет (решение 11).
/// </summary>
[Authorize(Policy = Policies.Content)]
public class BlogTermsController : ApiControllerBase
{
    private readonly IBlogCategoryService _kategorii;
    private readonly IBlogTagService _etiketi;

    public BlogTermsController(IBlogCategoryService kategorii, IBlogTagService etiketi)
    {
        _kategorii = kategorii;
        _etiketi = etiketi;
    }

    [HttpGet("api/blog/categories")]
    public async Task<IActionResult> Categories([FromQuery] string? search, CancellationToken cancellationToken) =>
        Ok(await _kategorii.ListAsync(search, cancellationToken));

    [HttpPost("api/blog/categories")]
    public async Task<IActionResult> CreateCategory(BlogCategoryRequest request, CancellationToken cancellationToken) =>
        Sazdaden(await _kategorii.CreateAsync(request, cancellationToken));

    [HttpPut("api/blog/categories/{id:guid}")]
    public async Task<IActionResult> UpdateCategory(
        Guid id,
        BlogCategoryRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _kategorii.UpdateAsync(id, request, cancellationToken));

    [HttpPost("api/blog/categories/delete")]
    public async Task<IActionResult> DeleteCategories(BlogIdsRequest request, CancellationToken cancellationToken) =>
        Ok(await _kategorii.DeleteAsync(request, cancellationToken));

    [HttpGet("api/blog/tags")]
    public async Task<IActionResult> Tags([FromQuery] BlogTagQuery query, CancellationToken cancellationToken) =>
        Ok(await _etiketi.ListAsync(query, cancellationToken));

    [HttpGet("api/blog/tags/options")]
    public async Task<IActionResult> TagOptions(CancellationToken cancellationToken) =>
        Ok(await _etiketi.OptionsAsync(cancellationToken));

    [HttpPost("api/blog/tags")]
    public async Task<IActionResult> CreateTag(BlogTagRequest request, CancellationToken cancellationToken) =>
        Sazdaden(await _etiketi.CreateAsync(request, cancellationToken));

    [HttpPut("api/blog/tags/{id:guid}")]
    public async Task<IActionResult> UpdateTag(Guid id, BlogTagRequest request, CancellationToken cancellationToken) =>
        Otgovor(await _etiketi.UpdateAsync(id, request, cancellationToken));

    [HttpPost("api/blog/tags/delete")]
    public async Task<IActionResult> DeleteTags(BlogIdsRequest request, CancellationToken cancellationToken) =>
        Ok(await _etiketi.DeleteAsync(request, cancellationToken));

    private IActionResult Sazdaden<T>(Result<T> rezultat) => rezultat.Succeeded
        ? StatusCode(StatusCodes.Status201Created, rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
}
