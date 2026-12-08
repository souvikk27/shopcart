using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore;

namespace MachineTest.Api.Data;

public interface IExecutionStrategyRunner
{
    Task ExecuteAsync(Func<Task> operation, CancellationToken cancellationToken);
}

public sealed class ExecutionStrategyRunner(IDbContextFactory<AppDbContext> contextFactory) : IExecutionStrategyRunner
{
    public async Task ExecuteAsync(Func<Task> operation, CancellationToken cancellationToken)
    {
        await using AppDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        IExecutionStrategy strategy = context.Database.CreateExecutionStrategy();

        // TRADE-OFF: create the user transaction inside the retry delegate because EF cannot replay an external transaction.
        // This prevents the InvalidOperationException caused by EnableRetryOnFailure combined with an outer transaction.
        await strategy.ExecuteAsync(async () =>
        {
            await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await operation();
            await transaction.CommitAsync(cancellationToken);
        });
    }
}
