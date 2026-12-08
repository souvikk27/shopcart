using MachineTest.Api.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MachineTest.Api.Reliability;

namespace MachineTest.Api.Middleware;

public sealed partial class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IHostEnvironment environment) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        int status = exception switch
        {
            UnauthorizedAccessException => StatusCodes.Status403Forbidden,
            KeyNotFoundException => StatusCodes.Status404NotFound,
            DbUpdateConcurrencyException => StatusCodes.Status409Conflict,
            ConcurrencyConflictException => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError
        };
        string code = exception switch
        {
            UnauthorizedAccessException => "forbidden",
            KeyNotFoundException => "not_found",
            DbUpdateConcurrencyException => "concurrency_conflict",
            ConcurrencyConflictException => "concurrency_conflict",
            _ => "unhandled_error"
        };

        UnhandledException(exception, status);
        ProblemDetails problem = ProblemDetailsFactory.Create(
            httpContext,
            status,
            code,
            environment.IsDevelopment() ? exception.Message : "An unexpected error occurred.");
        if (exception is ConcurrencyConflictException concurrency)
        {
            problem.Extensions["serverValues"] = concurrency.CurrentValue;
        }
        httpContext.Response.StatusCode = status;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled request exception mapped to {StatusCode}")]
    private partial void UnhandledException(Exception exception, int statusCode);
}
