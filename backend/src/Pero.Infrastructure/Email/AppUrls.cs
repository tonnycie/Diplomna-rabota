using Microsoft.Extensions.Options;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Media;

namespace Pero.Infrastructure.Email;

public class AppUrls : IAppUrls
{
    private readonly AppUrlOptions _nastroyki;

    public AppUrls(IOptions<AppUrlOptions> nastroyki)
    {
        _nastroyki = nastroyki.Value;
    }

    public string ResetPassword(string email, string token, AppZone zona) =>
        Sglobi(Osnova(zona), _nastroyki.ResetPasswordPath, email, token);

    /// <summary>
    /// Поканата е само за служебни профили — клиент не се кани, а се
    /// регистрира сам. Затова зона тук няма.
    /// </summary>
    public string AcceptInvite(string email, string token) =>
        Sglobi(_nastroyki.AdminBase, _nastroyki.AcceptInvitePath, email, token);

    public string ConfirmEmail(string email, string token) =>
        Sglobi(_nastroyki.StorefrontBase, _nastroyki.ConfirmEmailPath, email, token);

    /// <summary>
    /// `/porachka/PERO-2026-000123?token=…` във витрината.
    ///
    /// Не минава през `Sglobi`: там заявката е винаги имейл и токен, а тук
    /// номерът е част от ПЪТЯ. Номерът все пак се екранира — човек може да
    /// въведе каквото си иска в адреса, а този низ влиза в писмо.
    /// </summary>
    public string Order(string nomer, string token) =>
        _nastroyki.StorefrontBase.TrimEnd('/')
        + "/porachka/"
        + Uri.EscapeDataString(nomer)
        + "?token="
        + Uri.EscapeDataString(token);

    /// <summary>`/sklad` в панела — без заявка, защото екранът няма какво да приеме.</summary>
    public string Stock() => _nastroyki.AdminBase.TrimEnd('/') + "/sklad";

    public string MediaFile(Guid mediaAssetId, string? variant = null) =>
        _nastroyki.StorefrontBase.TrimEnd('/') + MediaUrls.Za(mediaAssetId, variant);

    /// <summary>
    /// Адресът на продукта. Slug-ът се екранира, макар нашите да са чист
    /// ASCII: адресът влиза в CSV, който отива в чужда система.
    /// </summary>
    public string ProductPage(string slug) =>
        _nastroyki.StorefrontBase.TrimEnd('/') + "/produkt/" + Uri.EscapeDataString(slug);

    public string FeedUrl(string token) =>
        _nastroyki.StorefrontBase.TrimEnd('/') + "/feeds/" + Uri.EscapeDataString(token);

    private string Osnova(AppZone zona) => zona switch
    {
        AppZone.Vitrina => _nastroyki.StorefrontBase,
        _ => _nastroyki.AdminBase,
    };

    private static string Sglobi(string osnova, string pat, string email, string token)
    {
        // Токенът на Identity е base64 и съдържа +, / и =. Без екраниране
        // браузърът чете плюса като празно място и токенът пристига друг —
        // а грешката изглежда като „връзката е изтекла“, не като грешка в адреса.
        var zapitvane =
            $"?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";

        return osnova.TrimEnd('/') + pat + zapitvane;
    }
}
