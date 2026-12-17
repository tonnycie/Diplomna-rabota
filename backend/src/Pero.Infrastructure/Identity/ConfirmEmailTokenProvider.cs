using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pero.Domain.Common;
using Pero.Domain.Identity;

namespace Pero.Infrastructure.Identity;

/// <summary>
/// Настройките на доставчика. Отделен ТИП по същата причина като при
/// поканата: Identity разрешава `IOptions&lt;...&gt;` по тип, значи различен
/// живот на токена иска различен тип настройки.
/// </summary>
public class ConfirmEmailTokenProviderOptions : DataProtectionTokenProviderOptions
{
    public ConfirmEmailTokenProviderOptions()
    {
        Name = SecurityDefaults.EmailConfirmationTokenProvider;
        TokenLifespan = SecurityDefaults.EmailConfirmationTokenLifespan;
    }
}

/// <summary>
/// Токени за потвърждение на имейл — седем дни вместо час.
///
/// Регистрира се и като `Tokens.EmailConfirmationTokenProvider`, затова
/// `GenerateEmailConfirmationTokenAsync` и `ConfirmEmailAsync` го ползват
/// наготово: услугата не знае, че доставчикът е сменен, и не бива да знае.
/// </summary>
public class ConfirmEmailTokenProvider : DataProtectorTokenProvider<AppUser>
{
    public ConfirmEmailTokenProvider(
        IDataProtectionProvider dataProtectionProvider,
        IOptions<ConfirmEmailTokenProviderOptions> options,
        ILogger<DataProtectorTokenProvider<AppUser>> logger)
        : base(dataProtectionProvider, options, logger)
    {
    }
}
