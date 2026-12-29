using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Common.Models;
using Pero.Application.Feeds;
using Pero.Domain.Common;

namespace Pero.Api.Controllers;

/// <summary>
/// Динамичните фидове (задача „Експорт/импорт“, Етап 3). Управлението е под
/// „каталог“; публичната точка е анонимна — платформата се представя с тайния
/// ключ в адреса, не с права.
/// </summary>
[Authorize(Policy = Policies.Catalog)]
public class FeedsController : ApiControllerBase
{
    private readonly IFeedService _fidove;

    public FeedsController(IFeedService fidove)
    {
        _fidove = fidove;
    }

    [HttpGet("api/feeds")]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await _fidove.ListAsync(cancellationToken));

    [HttpGet("api/feeds/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _fidove.GetAsync(id, cancellationToken));

    [HttpPost("api/feeds")]
    public async Task<IActionResult> Create(
        FeedSaveRequest request,
        CancellationToken cancellationToken)
    {
        var rezultat = await _fidove.CreateAsync(request, cancellationToken);

        return rezultat.Succeeded
            ? CreatedAtAction(nameof(Get), new { id = rezultat.Value!.Id }, rezultat.Value)
            : Fail(StatusCodes.Status400BadRequest, rezultat.Code, rezultat.Error);
    }

    [HttpPut("api/feeds/{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        FeedSaveRequest request,
        CancellationToken cancellationToken) =>
        Otgovor(await _fidove.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("api/feeds/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _fidove.DeleteAsync(id, cancellationToken));

    /// <summary>Нов таен ключ — старият адрес става 404 веднага.</summary>
    [HttpPost("api/feeds/{id:guid}/rotate-token")]
    public async Task<IActionResult> RotateToken(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _fidove.RotateTokenAsync(id, cancellationToken));

    /// <summary>„Генерирай сега“ — за проверка, без да се чака интервалът.</summary>
    [HttpPost("api/feeds/{id:guid}/generate")]
    public async Task<IActionResult> Generate(Guid id, CancellationToken cancellationToken) =>
        Otgovor(await _fidove.GenerateAsync(id, cancellationToken));

    /// <summary>
    /// Публичната точка: сервира последния генериран файл. Анонимна — тегли я
    /// Googlebot, не човек с токен; грешен или спрян ключ е 404, а не 403,
    /// за да не издава, че изобщо съществува фид.
    /// </summary>
    [HttpGet("/feeds/{token}")]
    [AllowAnonymous]
    public async Task<IActionResult> Public(string token, CancellationToken cancellationToken)
    {
        var fayl = await _fidove.PublicFileAsync(token, cancellationToken);

        if (fayl is null)
        {
            // Непознат ключ не се логва: няма фид, към който да се върже
            // редът, а лог по произволни низове от интернет е покана за шум.
            return NotFound();
        }

        var userAgent = Request.Headers.UserAgent.ToString();
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        // ETag-ът спира повторното сваляне: платформите теглят по график и
        // непроменен файл е само един 304.
        if (Request.Headers.IfNoneMatch.ToString().Contains(fayl.ETag, StringComparison.Ordinal))
        {
            fayl.Content.Dispose();

            await _fidove.LogFetchAsync(
                fayl.FeedId, StatusCodes.Status304NotModified, 0, userAgent, ip, cancellationToken);

            return StatusCode(StatusCodes.Status304NotModified);
        }

        await _fidove.LogFetchAsync(
            fayl.FeedId, StatusCodes.Status200OK, fayl.Bytes, userAgent, ip, cancellationToken);

        Response.Headers.ETag = fayl.ETag;
        Response.Headers.LastModified = fayl.LastModified.ToString("R");

        return File(fayl.Content, fayl.ContentType);
    }

    private IActionResult Otgovor<T>(Result<T> rezultat) => rezultat.Succeeded
        ? Ok(rezultat.Value)
        : Fail(
            rezultat.Code == "feed.not_found"
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest,
            rezultat.Code,
            rezultat.Error);
}
