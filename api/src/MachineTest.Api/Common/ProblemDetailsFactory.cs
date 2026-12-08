using Microsoft.AspNetCore.Mvc;

namespace MachineTest.Api.Common;

public static class ProblemDetailsFactory
{
    public static ProblemDetails Create(HttpContext context, int status, string errorCode, string detail)
    {
        return new ProblemDetails
        {
            Status = status,
            Title = status switch
            {
                StatusCodes.Status400BadRequest => "Validation failed",
                StatusCodes.Status401Unauthorized => "Authentication required",
                StatusCodes.Status403Forbidden => "Access denied",
                StatusCodes.Status404NotFound => "Resource not found",
                StatusCodes.Status409Conflict => "Conflict",
                StatusCodes.Status422UnprocessableEntity => "Request cannot be processed",
                StatusCodes.Status428PreconditionRequired => "Precondition required",
                StatusCodes.Status429TooManyRequests => "Too many requests",
                _ => "Request failed"
            },
            Detail = detail,
            Instance = context.Request.Path,
            Extensions =
            {
                ["traceId"] = context.TraceIdentifier,
                ["errorCode"] = errorCode,
                ["errors"] = Array.Empty<object>(),
                ["correlationId"] = context.Response.Headers["X-Correlation-Id"].ToString()
            }
        };
    }
}
