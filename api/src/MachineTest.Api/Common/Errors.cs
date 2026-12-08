using MachineTest.Api.Domain;
using Microsoft.AspNetCore.Mvc;

namespace MachineTest.Api.Common;

/// <summary>Expected business failures. The code suffix decides the HTTP status in <see cref="ResultHttpExtensions"/>.</summary>
public static class Errors
{
    public static ResultError NotFound(string what) => new("not_found", $"{what} was not found.");
    public static ResultError Forbidden(string message) => new("forbidden", message);
    public static ResultError InvalidState(string message) => new("invalid_state", message);
    public static ResultError InsufficientStock(string sku, int requested) => new("insufficient_stock", $"Not enough stock for {sku} (requested {requested}).");
    public static ResultError ProductUnavailable(Guid productId) => new("product_unavailable", $"Product {productId} does not exist or is not for sale.");
    public static ResultError Duplicate(string message) => new("duplicate", message);
    public static ResultError PreconditionRequired() => new("precondition_required", "An If-Match header with the current ETag is required.");
    public static ResultError Validation(string message) => new("validation_failed", message);
}

public static class ResultHttpExtensions
{
    public static int ToStatusCode(this ResultError error) => error.Code switch
    {
        "not_found" => StatusCodes.Status404NotFound,
        "forbidden" => StatusCodes.Status403Forbidden,
        "invalid_state" or "insufficient_stock" or "product_unavailable" or "duplicate" => StatusCodes.Status409Conflict,
        "precondition_required" => StatusCodes.Status428PreconditionRequired,
        _ => StatusCodes.Status400BadRequest
    };

    public static ObjectResult ToProblem(this ControllerBase controller, IReadOnlyList<ResultError> errors)
    {
        ResultError first = errors[0];
        int status = first.ToStatusCode();
        ProblemDetails problem = ProblemDetailsFactory.Create(controller.HttpContext, status, first.Code, first.Message);
        problem.Extensions["errors"] = errors.Select(error => new { error.Code, error.Message }).ToArray();
        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }

    /// <summary>Returns the value with its ETag header, or the mapped problem response.</summary>
    public static ActionResult<T> ToActionResult<T>(this ControllerBase controller, Result<T> result) where T : IHasETag
    {
        if (!result.IsSuccess)
        {
            return controller.ToProblem(result.Errors);
        }

        controller.Response.Headers.ETag = result.Value!.ETag;
        return controller.Ok(result.Value);
    }
}

public interface IHasETag
{
    string ETag { get; }
}
