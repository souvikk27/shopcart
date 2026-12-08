using MachineTest.Api.Auth;
using MachineTest.Api.Domain;
using MachineTest.Api.Reliability;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MachineTest.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<User, Role, Guid, UserClaim, UserRole, UserLogin, RoleClaim, UserToken, UserPasskey>(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        builder.Entity<User>().ToTable("Users");
        builder.Entity<Role>().ToTable("Roles");
        builder.Entity<UserClaim>().ToTable("UserClaims");
        builder.Entity<UserRole>().ToTable("UserRoles");
        builder.Entity<UserLogin>().ToTable("UserLogins");
        builder.Entity<RoleClaim>().ToTable("RoleClaims");
        builder.Entity<UserToken>().ToTable("UserTokens");
        builder.Entity<UserPasskey>().ToTable("UserPasskeys");
        builder.Entity<UserPasskey>().HasKey(passkey => new { passkey.UserId, passkey.CredentialId });
        builder.Entity<UserPasskey>().OwnsOne(passkey => passkey.Data);
        builder.Entity<User>().Property(user => user.TenantId).HasMaxLength(100).IsRequired();
        builder.Entity<User>().Property(user => user.CreatedAtUtc).HasPrecision(3);
        builder.Entity<Order>().HasQueryFilter(order => !order.IsDeleted);
        builder.Entity<OrderItem>().HasQueryFilter(item => !item.IsDeleted);
        builder.Entity<Product>().HasQueryFilter(product => !product.IsDeleted);
    }
}
