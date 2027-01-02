using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Blog;
using Pero.Application.Common.Models;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// „Коментари“ в панела (задача „Блог“, 6.1), под политика „съдържание“
/// (решение 2). Редакция няма (решение 13): коментарът се показва или не.
/// </summary>
[Route("api/blog/comments")]
[Authorize(Policy = Policies.Content)]
public class BlogCommentsController : ApiControllerBase
{
    private readonly IBlogCommentService _komentari;

    public BlogCommentsController(IBlogCommentService komentari)
    {
        _komentari = komentari;
    }

    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] BlogCommentQuery query, CancellationToken cancellationToken) =>
        Ok(await _komentari.SearchAsync(query, cancellationToken));

    [HttpGet("counts")]
    public async Task<IActionResult> Counts([FromQuery] Guid? postId, CancellationToken cancellationToken) =>
        Ok(await _komentari.CountsAsync(postId, cancellationToken));

    [HttpPost("status")]
    public async Task<IActionResult> Status(BlogCommentStatusRequest request, CancellationToken cancellationToken) =>
        Otgovor(await _komentari.SetStatusAsync(request, cancellationToken));

    [HttpPost("{id:guid}/reply")]
    public async Task<IActionResult> Reply(Guid id, BlogCommentReplyRequest request, CancellationToken cancellationToken)
    {
        var rezultat = await _komentari.ReplyAsync(id, request, cancellationToken);

        return rezultat.Succeeded
            ? StatusCode(StatusCodes.Status201Created, rezultat.Value)
            : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
    }

    [HttpPost("delete")]
    public async Task<IActionResult> Delete(BlogIdsRequest request, CancellationToken cancellationToken) =>
        Ok(await _komentari.DeleteAsync(request, cancellationToken));

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(TaxonomyStatus.Of(rezultat.Code), rezultat.Code, rezultat.Error);
}
