namespace Pero.Application.Common.Interfaces;

/// <summary>
/// Адресите в панела, към които сочат връзките в имейлите. Идват от
/// конфигурацията: при разработка са localhost, при предаване — истинският
/// домейн, и този низ няма работа зашит в кода на услугата.
/// </summary>
public interface IAppUrls
{
    /// <summary>Екранът „Нова парола“, с имейла и токена в адреса.</summary>
    string ResetPassword(string email, string token);

    /// <summary>Екранът, на който поканеният задава първата си парола.</summary>
    string AcceptInvite(string email, string token);
}
