using System.Security.Claims;
using Pero.Application.Common.Interfaces;

namespace Pero.Api.Services;

public class CurrentUserService : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;

    public CurrentUserService(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    public Guid? UserId =>
        Guid.TryParse(_accessor.HttpContext?.User.FindFirstValue("sub"), out var id) ? id : null;

    public string? Email => _accessor.HttpContext?.User.FindFirstValue("email");

    // От връзката, не от заглавка: X-Forwarded-For се подава от клиента и
    // се подправя. Зад обратно прокси се включва ForwardedHeaders — това е
    // работа за Етап 23, не за дневника.
    public string? Ip => _accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public bool IsAuthenticated => _accessor.HttpContext?.User.Identity?.IsAuthenticated ?? false;

    public bool IsInRole(string role) => _accessor.HttpContext?.User.IsInRole(role) ?? false;
}
