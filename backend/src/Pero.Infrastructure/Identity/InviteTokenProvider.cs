using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pero.Domain.Common;
using Pero.Domain.Identity;

namespace Pero.Infrastructure.Identity;

/// <summary>
/// Настройките на доставчика. Отделен ТИП, не само отделно име: Identity
/// подава на доставчика `IOptions&lt;DataProtectionTokenProviderOptions&gt;`,
/// което се разрешава по тип — значи различен живот на токена иска различен
/// тип настройки.
/// </summary>
public class InviteTokenProviderOptions : DataProtectionTokenProviderOptions
{
    public InviteTokenProviderOptions()
    {
        Name = SecurityDefaults.InviteTokenProvider;
        TokenLifespan = SecurityDefaults.InviteTokenLifespan;
    }
}

/// <summary>
/// Токени за покани — седем дни, вместо час като при нулиране на парола.
/// Токенът носи в себе си `SecurityStamp`-а на потребителя, затова става
/// невалиден в момента, в който му се зададе парола: еднократността идва
/// наготово, без да се пази употребен токен някъде.
/// </summary>
public class InviteTokenProvider : DataProtectorTokenProvider<AppUser>
{
    public InviteTokenProvider(
        IDataProtectionProvider dataProtectionProvider,
        IOptions<InviteTokenProviderOptions> options,
        ILogger<DataProtectorTokenProvider<AppUser>> logger)
        : base(dataProtectionProvider, options, logger)
    {
    }
}
