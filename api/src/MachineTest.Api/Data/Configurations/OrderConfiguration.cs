using MachineTest.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MachineTest.Api.Data.Configurations;

public sealed class OrderConfiguration : BaseEntityConfiguration<Order>
{
    public override void Configure(EntityTypeBuilder<Order> builder)
    {
        base.Configure(builder);
        builder.Property(order => order.Number).HasMaxLength(40).IsRequired();
        builder.Property(order => order.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(order => order.TotalAmount).HasPrecision(18, 2);
        builder.Property(order => order.Notes).HasMaxLength(500);
        builder.Property(order => order.RejectionReason).HasMaxLength(500);
        builder.Property(order => order.DecidedAtUtc).HasPrecision(3);
        builder.Property(order => order.Version).IsRowVersion();
        builder.Ignore(order => order.HoldsStock);
        builder.HasIndex(order => order.Number).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasIndex(order => new { order.CustomerId, order.Status });
        builder.HasIndex(order => order.Status);
        builder.HasMany(order => order.Items).WithOne(item => item.Order).HasForeignKey(item => item.OrderId);

        // Restrict: users are deactivated, never deleted, so order history keeps its customer and approver.
        builder.HasOne(order => order.Customer).WithMany().HasForeignKey(order => order.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(order => order.DecidedBy).WithMany().HasForeignKey(order => order.DecidedById).OnDelete(DeleteBehavior.Restrict);
    }
}
