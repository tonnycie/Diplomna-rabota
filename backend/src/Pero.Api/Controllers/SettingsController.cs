using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;

namespace Pero.Api.Controllers;

/// <summary>
/// Публичните настройки на сайта — това, което хедърът и футърът четат при
/// зареждане. Връща само ключовете с префикс „Site.“: разрешителен списък,
/// за да не изтече настройка, добавена по-късно за вътрешна употреба.
/// </summary>
[Route("api/settings")]
public class SettingsController : ApiControllerBase
{
    private readonly IPeroDbContext _context;

    public SettingsController(IPeroDbContext context)
    {
        _context = context;
    }

    [HttpGet("public")]
    [AllowAnonymous]
    public async Task<IActionResult> Public(CancellationToken cancellationToken)
    {
        var settings = await _context.SiteSettings
            .Where(setting => setting.Key.StartsWith("Site."))
            .ToDictionaryAsync(
                setting => setting.Key,
                setting => setting.Value ?? string.Empty,
                cancellationToken);

        return Ok(new
        {
            name = settings.GetValueOrDefault("Site.Name", "Перо"),
            tagline = settings.GetValueOrDefault("Site.Tagline", string.Empty),
            email = settings.GetValueOrDefault("Site.Email", string.Empty),
            phone = settings.GetValueOrDefault("Site.Phone", string.Empty),
            address = settings.GetValueOrDefault("Site.Address", string.Empty),
            workingHours = settings.GetValueOrDefault("Site.WorkingHours", string.Empty),
        });
    }
}