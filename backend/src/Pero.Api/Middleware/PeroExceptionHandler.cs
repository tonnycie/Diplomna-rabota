using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Pero.Application.Common.Exceptions;

namespace Pero.Api.Middleware;

/// <summary>
/// Превръща всяко необработено изключение в еднообразен ProblemDetails.
/// Клиентът никога не вижда stack trace — подробностите отиват в лога.
/// </summary>
public class PeroExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetails;
    private readonly ILogger<PeroExceptionHandler> _logger;

    public PeroExceptionHandler(
        IProblemDetailsService problemDetails,
        ILogger<PeroExceptionHandler> logger)
    {
        _problemDetails = problemDetails;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext context,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, title, code) = Map(exception);

        if (status >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(
                exception,
                "Необработена грешка при {Method} {Path}",
                context.Request.Method,
                context.Request.Path);
        }
        else
        {
            _logger.LogWarning(
                "{Code} при {Method} {Path}: {Message}",
                code,
                context.Request.Method,
                context.Request.Path,
                exception.Message);
        }

        context.Response.StatusCode = status;

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
        };

        problem.Extensions["code"] = code;

        if (exception is ValidationException validation)
        {
            problem.Extensions["errors"] = validation.Errors;
        }

        return await _problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = problem,
        });
    }

    private static (int Status, string Title, string Code) Map(Exception exception) => exception switch
    {
        ValidationException => (StatusCodes.Status400BadRequest, "Данните не са валидни.", "validation_failed"),
        NotFoundException notFound => (StatusCodes.Status404NotFound, notFound.Message, "not_found"),
        ConflictException conflict => (StatusCodes.Status409Conflict, conflict.Message, "conflict"),
        ForbiddenException forbidden => (StatusCodes.Status403Forbidden, forbidden.Message, "forbidden"),
        _ => (StatusCodes.Status500InternalServerError, "Възникна неочаквана грешка.", "server_error"),
    };
}