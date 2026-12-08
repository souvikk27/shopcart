using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MachineTest.Api.Data.Interceptors;

public sealed partial class SlowQueryInterceptor(ILogger<SlowQueryInterceptor> logger, IConfiguration configuration) : DbCommandInterceptor
{
    private int ThresholdMilliseconds => configuration.GetValue("Database:SlowQueryThresholdMs", 500);

    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        LogIfSlow(command, eventData);
        return ValueTask.FromResult(result);
    }

    public override ValueTask<object?> ScalarExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        object? result,
        CancellationToken cancellationToken = default)
    {
        LogIfSlow(command, eventData);
        return ValueTask.FromResult(result);
    }

    public override ValueTask<int> NonQueryExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        LogIfSlow(command, eventData);
        return ValueTask.FromResult(result);
    }

    private void LogIfSlow(DbCommand command, CommandExecutedEventData eventData)
    {
        if (eventData.Duration.TotalMilliseconds >= ThresholdMilliseconds)
        {
            SlowQuery(eventData.Duration.TotalMilliseconds, command.CommandText);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Slow EF query {ElapsedMs}ms: {CommandText}")]
    private partial void SlowQuery(double elapsedMs, string commandText);
}
