using System.Data;
using MachineTest.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MachineTest.Api.Data;

public interface ITransactionRunner
{
    /// <summary>
    /// Runs <paramref name="operation"/> in one database transaction on a fresh context.
    /// The transaction commits only when the operation returns a successful result; any failure result or exception rolls back.
    /// </summary>
    Task<Result<T>> ExecuteAsync<T>(Func<AppDbContext, Task<Result<T>>> operation, CancellationToken cancellationToken);
}

public sealed class TransactionRunner(IDbContextFactory<AppDbContext> contextFactory) : ITransactionRunner
{
    public async Task<Result<T>> ExecuteAsync<T>(Func<AppDbContext, Task<Result<T>>> operation, CancellationToken cancellationToken)
    {
        await using AppDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        IExecutionStrategy strategy = context.Database.CreateExecutionStrategy();

        // TRADE-OFF: the transaction lives inside the retry delegate and the change tracker is reset per attempt,
        // because EnableRetryOnFailure replays the whole delegate and cannot resume an outer transaction.
        return await strategy.ExecuteAsync(async () =>
        {
            context.ChangeTracker.Clear();
            await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            Result<T> result = await operation(context);
            if (result.IsSuccess)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            else
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            return result;
        });
    }
}

/// <summary>Race-safe stock movements. Every change is a single conditional UPDATE, never read-modify-write.</summary>
public static class StockLedger
{
    /// <summary>
    /// Atomically takes <paramref name="quantity"/> units. Returns false when there is not enough stock,
    /// or the product is inactive or deleted. Two concurrent buyers of the last unit cannot both succeed:
    /// SQL Server takes an update lock on the row, so the second UPDATE re-evaluates the WHERE clause after the first commits.
    /// </summary>
    public static async Task<bool> TryReserveAsync(AppDbContext context, Guid productId, int quantity, CancellationToken cancellationToken)
    {
        int affected = await context.Products
            .Where(product => product.Id == productId && product.IsActive && product.StockQuantity >= quantity)
            .ExecuteUpdateAsync(update => update.SetProperty(product => product.StockQuantity, product => product.StockQuantity - quantity), cancellationToken);
        return affected == 1;
    }

    /// <summary>Returns units to stock (order rejected, cancelled, deleted, or edited down). Ignores the active flag on purpose.</summary>
    public static Task ReleaseAsync(AppDbContext context, Guid productId, int quantity, CancellationToken cancellationToken)
    {
        return context.Products
            .IgnoreQueryFilters()
            .Where(product => product.Id == productId)
            .ExecuteUpdateAsync(update => update.SetProperty(product => product.StockQuantity, product => product.StockQuantity + quantity), cancellationToken);
    }
}
