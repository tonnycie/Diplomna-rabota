using Hangfire.Dashboard;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Pero.Domain.Common;

namespace Pero.Api.Filters;

/// <summary>
/// Панелът на Hangfire е страница в браузър, а браузърът не носи заглавка
/// Authorization. Затова токенът се приема и от адреса (?access_token=...),
/// проверява се с точно същите параметри като при API-то, и се иска роля
/// „Администратор“.
/// </summary>
public class HangfireAdminFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var http = context.GetHttpContext();

        if (http.User.Identity?.IsAuthenticated == true
            && http.User.IsInRole(Roles.Administrator))
        {
            return true;
        }

        var token = http.Request.Query["access_token"].ToString();

        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var parameters = http.RequestServices
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme)
            .TokenValidationParameters;

        var result = new JsonWebTokenHandler()
            .ValidateTokenAsync(token, parameters)
            .GetAwaiter()
            .GetResult();

        return result.IsValid
            && result.ClaimsIdentity.HasClaim("role", Roles.Administrator);
    }
}