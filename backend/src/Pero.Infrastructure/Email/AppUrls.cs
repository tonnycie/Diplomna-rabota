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

    public string ResetPassword(string email, string token) =>
        Sglobi(_nastroyki.ResetPasswordPath, email, token);

    public string AcceptInvite(string email, string token) =>
        Sglobi(_nastroyki.AcceptInvitePath, email, token);

    private string Sglobi(string pat, string email, string token)
    {
        // Токенът на Identity е base64 и съдържа +, / и =. Без екраниране
        // браузърът чете плюса като празно място и токенът пристига друг —
        // а грешката изглежда като „връзката е изтекла“, не като грешка в адреса.
        var zapitvane =
            $"?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";

        return _nastroyki.AdminBase.TrimEnd('/') + pat + zapitvane;
    }
}
