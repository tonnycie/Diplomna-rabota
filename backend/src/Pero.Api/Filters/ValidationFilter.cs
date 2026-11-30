using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;
using PeroValidationException = Pero.Application.Common.Exceptions.ValidationException;

namespace Pero.Api.Filters;

/// <summary>
/// Пуска подходящия валидатор върху всеки аргумент на действието. Контролерите
/// не викат валидация ръчно, значи не могат и да я забравят.
/// </summary>
public class ValidationFilter : IAsyncActionFilter
{
    private readonly IServiceProvider _services;

    public ValidationFilter(IServiceProvider services)
    {
        _services = services;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var errors = new Dictionary<string, string[]>();

        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
            {
                continue;
            }

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());

            if (_services.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument));

            if (result.IsValid)
            {
                continue;
            }

            foreach (var group in result.Errors.GroupBy(failure => failure.PropertyName))
            {
                errors[group.Key] = group.Select(failure => failure.ErrorMessage).ToArray();
            }
        }

        if (errors.Count > 0)
        {
            throw new PeroValidationException(errors);
        }

        await next();
    }
}