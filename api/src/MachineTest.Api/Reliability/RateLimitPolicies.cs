using System.Threading.RateLimiting;
using MachineTest.Api.Common;
using Microsoft.AspNetCore.RateLimiting;

namespace MachineTest.Api.Reliability;

public static class RateLimitPolicies
{
    public static void Configure(RateLimiterOptions options)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = async (context, cancellationToken) =>
        {
            context.HttpContext.Response.Headers.RetryAfter = "10";
            context.HttpContext.Response.ContentType = "application/problem+json";
            await context.HttpContext.Response.WriteAsJsonAsync(ProblemDetailsFactory.Create(context.HttpContext, 429, "rate_limit_exceeded", "Request rate limit exceeded."), cancellationToken);
        };
        options.AddPolicy("Api", httpContext => RateLimitPartition.GetTokenBucketLimiter(
            httpContext.User.FindFirst("sub")?.Value ?? $"ip:{httpContext.Connection.RemoteIpAddress}",
            _ => new TokenBucketRateLimiterOptions { TokenLimit = 60, TokensPerPeriod = 60, ReplenishmentPeriod = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
        options.AddPolicy("AuthStrict", httpContext => RateLimitPartition.GetFixedWindowLimiter(
            $"ip:{httpContext.Connection.RemoteIpAddress}",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));

        // Refresh runs on every page load and every 15 minutes per tab, so it cannot share the 5/min password budget;
        // it is not a credential-guessing surface because the 512-bit cookie value cannot be brute-forced.
        options.AddPolicy("AuthRefresh", httpContext => RateLimitPartition.GetFixedWindowLimiter(
            $"ip:{httpContext.Connection.RemoteIpAddress}",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
    }
}
