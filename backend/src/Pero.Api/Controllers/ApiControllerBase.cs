using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Pero.Api.Controllers;


[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>
    /// Отговор при очаквана грешка, в същата форма, която връща и обработчикът
    /// на изключения — за да има клиентът един формат, не два.
    /// </summary>
    protected ObjectResult Fail(int statusCode, string? code, string? message)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = message,
            Instance = $"{Request.Method} {Request.Path}",
        };

        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = Activity.Current?.Id ?? HttpContext.TraceIdentifier;

        return StatusCode(statusCode, problem);
    }
}