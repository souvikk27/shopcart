using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MachineTest.Api.Middleware;

public sealed class ValidationFilter(IServiceProvider serviceProvider) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (object? argument in context.ActionArguments.Values.Where(value => value is not null))
        {
            Type validatorType = typeof(IValidator<>).MakeGenericType(argument!.GetType());
            if (serviceProvider.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            FluentValidation.Results.ValidationResult result = await validator.ValidateAsync(new ValidationContext<object>(argument));
            if (!result.IsValid)
            {
                context.ModelState.Clear();
                foreach (FluentValidation.Results.ValidationFailure failure in result.Errors)
                {
                    context.ModelState.AddModelError(failure.PropertyName, failure.ErrorMessage);
                }

                context.Result = new BadRequestObjectResult(new ValidationProblemDetails(context.ModelState)
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Validation failed",
                    Extensions = { ["traceId"] = context.HttpContext.TraceIdentifier, ["errorCode"] = "validation_failed", ["errors"] = result.Errors.Select(error => new { error.PropertyName, error.ErrorMessage }).ToArray() }
                });
                return;
            }
        }

        await next();
    }
}
