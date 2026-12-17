using Microsoft.Extensions.Options;
using Pero.Application.Common.Interfaces;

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
