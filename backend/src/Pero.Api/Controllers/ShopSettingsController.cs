using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Carts;
using Pero.Domain.Common;
using Pero.Domain.Settings;

namespace Pero.Api.Controllers;

/// <summary>
/// Търговските настройки на магазина (Етап 10).
///
/// Политика `Admin`, не `Catalog`: прагът за безплатна доставка важи за всяка
/// поръчка и една грешка в него пипа целия магазин наведнъж. Управителят
/// пипа цени на продукти; праговете са настройка на магазина.
///
/// Свой контролер, не разширение на `SettingsController`: онзи е ПУБЛИЧЕН и
/// връща само `Site.` по разрешителен списък. Нова настройка, сложена там,
/// би изтекла публично в деня, в който някой разшири списъка по невнимание.
/// </summary>
[Route("api/shop")]
[Authorize(Policy = Policies.Admin)]
public class ShopSettingsController : ApiControllerBase
{
    private readonly IPeroDbContext _context;
    private readonly IDateTime _clock;

    public ShopSettingsController(IPeroDbContext context, IDateTime clock)
    {
        _context = context;
        _clock = clock;
    }

    [HttpGet("settings")]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var stoynost = await _context.SiteSettings
            .AsNoTracking()
            .Where(red => red.Key == ShopSettingKeys.PragBezplatnaDostavka)
            .Select(red => red.Value)
            .FirstOrDefaultAsync(cancellationToken);

        return Ok(new ShopSettingsView(FreeShipping.OtNastroyka(stoynost)));
    }

    [HttpPut("settings")]
    public async Task<IActionResult> Set(
        ShopSettingsRequest request,
        CancellationToken cancellationToken)
    {
        if (request.FreeShippingThreshold < 0m)
        {
            return Fail(
                StatusCodes.Status400BadRequest,
                "shop.threshold_negative",
                "Прагът не може да е отрицателен. Нула изключва безплатната доставка.");
        }

        // Таванът не е каприз: праг от милион прави лентата безсмислена, а
        // празна лента на всяка страница е по-лоша от липсваща.
        if (request.FreeShippingThreshold > 10_000m)
        {
            return Fail(
                StatusCodes.Status400BadRequest,
                "shop.threshold_too_high",
                "Прагът е неправдоподобно висок.");
        }

        var red = await _context.SiteSettings
            .FirstOrDefaultAsync(
                nastroyka => nastroyka.Key == ShopSettingKeys.PragBezplatnaDostavka,
                cancellationToken);

        // `InvariantCulture`: прагът се чете със същата култура, значи запис с
        // десетична запетая би станал нечетим в деня, в който сървърът тръгне
        // с български locale.
        var stoynost = request.FreeShippingThreshold.ToString(CultureInfo.InvariantCulture);

        if (red is null)
        {
            _context.SiteSettings.Add(new SiteSetting
            {
                Key = ShopSettingKeys.PragBezplatnaDostavka,
                Value = stoynost,
                UpdatedAt = _clock.Now,
            });
        }
        else
        {
            red.Value = stoynost;
            red.UpdatedAt = _clock.Now;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new ShopSettingsView(request.FreeShippingThreshold));
    }
}

public record ShopSettingsView(decimal FreeShippingThreshold);

public record ShopSettingsRequest(decimal FreeShippingThreshold);
