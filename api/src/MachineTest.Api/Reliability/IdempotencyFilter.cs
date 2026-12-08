using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MachineTest.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace MachineTest.Api.Reliability;

[AttributeUsage(AttributeTargets.Method)]
public sealed class IdempotentAttribute : ServiceFilterAttribute
{
    public IdempotentAttribute() : base(typeof(IdempotencyFilter)) { }
}

public sealed partial class IdempotencyFilter(AppDbContext dbContext, TimeProvider timeProvider, ILogger<IdempotencyFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!context.HttpContext.Request.Headers.TryGetValue("Idempotency-Key", out Microsoft.Extensions.Primitives.StringValues values) || string.IsNullOrWhiteSpace(values))
        {
            context.Result = new UnprocessableEntityObjectResult(new { errorCode = "idempotency_key_required" });
            return;
        }

        string key = values.ToString();
        string userId = context.HttpContext.User.FindFirst("sub")?.Value ?? "anonymous";
        string route = context.HttpContext.Request.Path;
        string requestHash = Hash(JsonSerializer.Serialize(context.ActionArguments
            .Where(argument => argument.Value is not CancellationToken)
            .ToDictionary(argument => argument.Key, argument => argument.Value)));
        IdempotencyRecord? existing = await dbContext.IdempotencyRecords.SingleOrDefaultAsync(record => record.Key == key && record.UserId == userId && record.Route == route, context.HttpContext.RequestAborted);
        if (existing is not null)
        {
            context.Result = existing.RequestHash != requestHash
                ? new UnprocessableEntityObjectResult(new { errorCode = "idempotency_payload_mismatch" })
                : existing.StatusCode == 0
                    // The first request with this key is still running: do not replay an empty response.
                    ? new ConflictObjectResult(new { errorCode = "idempotency_in_progress" })
                    : new ContentResult { StatusCode = existing.StatusCode, ContentType = "application/json", Content = existing.ResponseBody };
            return;
        }

        IdempotencyRecord record = new() { Key = key, UserId = userId, Route = route, RequestHash = requestHash, ExpiresAtUtc = timeProvider.GetUtcNow().AddHours(24) };
        dbContext.Add(record);
        try
        {
            await dbContext.SaveChangesAsync(context.HttpContext.RequestAborted);
        }
        catch (DbUpdateException exception) when (exception.InnerException is not null)
        {
            ConcurrentRace(key);
            context.Result = new ConflictObjectResult(new { errorCode = "idempotency_in_progress" });
            return;
        }

        ActionExecutedContext executed = await next();
        int statusCode = (executed.Result as ObjectResult)?.StatusCode ?? StatusCodes.Status200OK;
        if (executed.Exception is null && executed.Result is ObjectResult objectResult && statusCode is >= 200 and < 300)
        {
            record.StatusCode = statusCode;
            record.ResponseBody = JsonSerializer.Serialize(objectResult.Value, JsonOptions);
            await dbContext.SaveChangesAsync(CancellationToken.None);
            return;
        }

        // TRADE-OFF: only successes are replayed. A business failure (for example out of stock) frees the key,
        // so the same checkout can be retried after the cause is fixed instead of replaying the old 409 for 24 hours.
        dbContext.IdempotencyRecords.Remove(record);
        await dbContext.SaveChangesAsync(CancellationToken.None);
    }

    // Replays must match the live camelCase response, not System.Text.Json's PascalCase default.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    [LoggerMessage(Level = LogLevel.Information, Message = "Concurrent idempotency key race for {Key}")]
    private partial void ConcurrentRace(string key);
}
