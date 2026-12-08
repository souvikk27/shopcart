using Serilog.Core;
using Serilog.Events;

namespace MachineTest.Api.Logging;

public sealed class UserTraceEnricher(IHttpContextAccessor accessor) : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        string traceId = System.Diagnostics.Activity.Current?.TraceId.ToString() ?? accessor.HttpContext?.TraceIdentifier ?? "none";
        string userId = accessor.HttpContext?.User.FindFirst("sub")?.Value ?? "anonymous";
        logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty("TraceId", traceId));
        logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty("UserId", userId));
    }
}
