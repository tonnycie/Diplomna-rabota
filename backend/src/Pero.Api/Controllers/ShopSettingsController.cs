using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Carts;
using Pero.Domain.Common;
using Pero.Domain.Settings;
using Pero.Domain.Shipping;

namespace Pero.Api.Controllers;

/// <summary>
/// Търговските настройки на магазина (Етап 10, разширени в Етап 11).
///
/// Политика `Admin`, не `Catalog`: прагът, ставката на ДДС и часът на
/// приключване важат за всяка поръчка и една грешка в тях пипа целия магазин
/// наведнъж. Управителят пипа цени на продукти; праговете са настройка.
///
/// Свой контролер, не разширение на `SettingsController`: онзи е ПУБЛИЧЕН и
/// връща само `Site.` по разрешителен списък. Нова настройка, сложена там,
/// би изтекла публично в деня, в който някой разшири списъка по невнимание —
/// а банковата сметка е точно такава настройка.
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
        var redove = await VsichkiAsync(cancellationToken);

        return Ok(new ShopSettingsView(
            FreeShipping.OtNastroyka(redove.GetValueOrDefault(ShopSettingKeys.PragBezplatnaDostavka)),
            VatBreakdown.OtNastroyka(redove.GetValueOrDefault(ShopSettingKeys.StavkaDDS)),
            ShopSettingKeys.ProchetiChas(redove.GetValueOrDefault(ShopSettingKeys.ChasNaPriklyuchvane)),
            redove.GetValueOrDefault(ShopSettingKeys.BankaIme) ?? string.Empty,
            redove.GetValueOrDefault(ShopSettingKeys.BankaIban) ?? string.Empty,
            redove.GetValueOrDefault(ShopSettingKeys.BankaBic) ?? string.Empty,
            redove.GetValueOrDefault(ShopSettingKeys.BankaPoluchatel) ?? string.Empty,
            redove.GetValueOrDefault(ShopSettingKeys.GoogleProductCategory) ?? string.Empty));
    }

    /// <summary>
    /// Запис на подадените полета. **Липсващо поле значи „не го пипай“**
    /// (Р250, както `null` при доставката на продукта, Р214): запис само с
    /// прага иначе нулираше ДДС и часа и чистеше банковите данни. Празен низ в
    /// текстово поле го ИЗЧИСТВА — това е изричното „няма“.
    /// </summary>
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
        if (request.FreeShippingThreshold > ShippingLimits.PragMaks)
        {
            return Fail(
                StatusCodes.Status400BadRequest,
                "shop.threshold_too_high",
                "Прагът е неправдоподобно висок.");
        }

        // Трети знак е стотинка, която базата на поръчките няма: 50,005 € би
        // бил праг, който никоя сума в евро не достига точно.
        if (request.FreeShippingThreshold is { } prag && !ShippingLimits.DoDvaZnaka(prag))
        {
            return Fail(
                StatusCodes.Status400BadRequest,
                "shop.threshold_precision",
                "Прагът е с до две цифри след запетаята.");
        }

        // Ставката е ДЕСЕТИЧНА ДРОБ, не проценти (Р110). „20“ вместо „0.20“ е
        // най-вероятната печатна грешка тук и най-скъпата: данък над сто
        // процента прави всяка фактура невярна.
        if (request.VatRate is { } stavka && !VatBreakdown.Validna(stavka))
        {
            return Fail(
                StatusCodes.Status400BadRequest,
                "shop.invalid_vat_rate",
                "Ставката се въвежда като десетична дроб: 0,20 за двайсет процента.");
        }

        if (request.CutOffHour is < 0 or > 23)
        {
            return Fail(
                StatusCodes.Status400BadRequest,
                "shop.invalid_cutoff_hour",
                "Часът на приключване е цяло число от 0 до 23.");
        }

        var dvoyki = new List<(string Klyuch, string Stoynost)>();

        void Dobavi(string klyuch, string? stoynost)
        {
            if (stoynost is not null)
            {
                dvoyki.Add((klyuch, stoynost));
            }
        }

        Dobavi(ShopSettingKeys.PragBezplatnaDostavka, Chislo(request.FreeShippingThreshold));
        Dobavi(ShopSettingKeys.StavkaDDS, Chislo(request.VatRate));
        Dobavi(ShopSettingKeys.ChasNaPriklyuchvane, request.CutOffHour?.ToString(CultureInfo.InvariantCulture));
        Dobavi(ShopSettingKeys.BankaIme, Podrjazan(request.BankName));
        Dobavi(ShopSettingKeys.BankaIban, PodrjazanBezIntervali(request.BankIban));
        Dobavi(ShopSettingKeys.BankaBic, PodrjazanBezIntervali(request.BankBic));
        Dobavi(ShopSettingKeys.BankaPoluchatel, Podrjazan(request.BankHolder));

        // Фидовете (задача „Експорт/импорт“, решение 1): едната обща
        // стойност за google_product_category. Празно = не се праща.
        Dobavi(ShopSettingKeys.GoogleProductCategory, Podrjazan(request.GoogleProductCategory));

        if (dvoyki.Count > 0)
        {
            await ZapishiAsync(cancellationToken, [.. dvoyki]);
        }

        return await Get(cancellationToken);
    }

    // --- Помощници ---------------------------------------------------------

    private async Task<Dictionary<string, string?>> VsichkiAsync(CancellationToken cancellationToken) =>
        await _context.SiteSettings
            .AsNoTracking()
            .Where(red => red.Key.StartsWith(ShopSettingKeys.Prefiks))
            .ToDictionaryAsync(red => red.Key, red => red.Value, cancellationToken);

    private async Task ZapishiAsync(
        CancellationToken cancellationToken,
        params (string Klyuch, string Stoynost)[] dvoyki)
    {
        var klyuchove = dvoyki.Select(dvoyka => dvoyka.Klyuch).ToList();

        var sashtestvuvashti = await _context.SiteSettings
            .Where(red => klyuchove.Contains(red.Key))
            .ToDictionaryAsync(red => red.Key, cancellationToken);

        var sega = _clock.Now;

        foreach (var (klyuch, stoynost) in dvoyki)
        {
            if (sashtestvuvashti.TryGetValue(klyuch, out var red))
            {
                red.Value = stoynost;
                red.UpdatedAt = sega;
            }
            else
            {
                _context.SiteSettings.Add(new SiteSetting
                {
                    Key = klyuch,
                    Value = stoynost,
                    UpdatedAt = sega,
                });
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// `InvariantCulture`: числото се чете със същата култура, значи запис с
    /// десетична запетая би станал нечетим в деня, в който сървърът тръгне с
    /// български locale.
    /// </summary>
    private static string? Chislo(decimal? stoynost) =>
        stoynost?.ToString(CultureInfo.InvariantCulture);

    private static string? Podrjazan(string? stoynost) => stoynost?.Trim();

    /// <summary>
    /// IBAN и BIC без интервали. Хората ги пишат на групи по четири („BG80
    /// BNBG 9661 …“), а банковият софтуер ги иска слети — и сверяването на
    /// два IBAN-а, единият с интервали, е източник на „не съвпадат“.
    /// </summary>
    private static string? PodrjazanBezIntervali(string? stoynost) =>
        stoynost?.Replace(" ", string.Empty).Trim().ToUpperInvariant();
}

public record ShopSettingsView(
    decimal FreeShippingThreshold,
    decimal VatRate,
    int CutOffHour,
    string BankName,
    string BankIban,
    string BankBic,
    string BankHolder,
    string GoogleProductCategory);

/// <summary>Всяко поле е по избор: липсващото остава, каквото е записано (Р250).</summary>
public record ShopSettingsRequest(
    decimal? FreeShippingThreshold = null,
    decimal? VatRate = null,
    int? CutOffHour = null,
    string? BankName = null,
    string? BankIban = null,
    string? BankBic = null,
    string? BankHolder = null,
    string? GoogleProductCategory = null);
