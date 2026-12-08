using System.Text.Json;
using MachineTest.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MachineTest.Api.Data.Interceptors;

public sealed class AuditingSaveChangesInterceptor(IHttpContextAccessor httpContextAccessor) : SaveChangesInterceptor
{
    private static readonly AsyncLocal<List<AuditLog>?> PendingAudits = new();

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        AppDbContext context = (AppDbContext)eventData.Context!;
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string? userId = httpContextAccessor.HttpContext?.User.FindFirst("sub")?.Value;
        List<AuditLog> audits = [];

        foreach (Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is not BaseEntity entity)
            {
                continue;
            }

            if (entry.State == EntityState.Added)
            {
                entity.CreatedAtUtc = now;
                entity.CreatedBy = userId;
            }
            else if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                entity.UpdatedAtUtc = now;
                entity.UpdatedBy = userId;
                if (entry.Entity is ISoftDeletable softDeleted && entry.State == EntityState.Deleted)
                {
                    softDeleted.IsDeleted = true;
                    softDeleted.DeletedAtUtc = now;
                    entry.State = EntityState.Modified;
                }
            }

            if (entry.Entity is IAuditableEntity && entry.State != EntityState.Unchanged)
            {
                audits.Add(new AuditLog
                {
                    EntityName = entry.Metadata.ClrType.Name,
                    EntityId = entity.Id.ToString("D"),
                    Action = entry.State.ToString(),
                    UserId = userId,
                    OccurredAtUtc = now,
                    ChangesJson = JsonSerializer.Serialize(entry.Properties
                        .Where(property => property.IsModified || entry.State == EntityState.Added)
                        .ToDictionary(property => property.Metadata.Name, property => property.CurrentValue))
                });
            }
        }

        PendingAudits.Value = audits;
        return ValueTask.FromResult(result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        List<AuditLog>? audits = PendingAudits.Value;
        PendingAudits.Value = null;
        if (audits is { Count: > 0 } && eventData.Context is AppDbContext context)
        {
            // TRADE-OFF: write after the primary save so generated keys and row versions are available.
            // This prevents audit rows from containing temporary EF keys; callers using an explicit transaction keep atomicity.
            context.AuditLogs.AddRange(audits);
            await context.SaveChangesAsync(cancellationToken);
        }

        return result;
    }
}
