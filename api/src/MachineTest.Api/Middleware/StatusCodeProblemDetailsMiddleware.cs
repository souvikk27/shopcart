using MachineTest.Api.Common;
using Microsoft.AspNetCore.Mvc;

namespace MachineTest.Api.Middleware;

public sealed class StatusCodeProblemDetailsMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        await next(context);
        if (context.Response.HasStarted || context.Response.ContentLength is not null || context.Response.StatusCode is not (401 or 403 or 404))
        {
            return;
        }

        ProblemDetails problem = ProblemDetailsFactory.Create(
            context,
            context.Response.StatusCode,
            context.Response.StatusCode switch { 401 => "unauthorized", 403 => "forbidden", _ => "not_found" },
            "The requested resource could not be returned.");
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(problem);
    }
}
