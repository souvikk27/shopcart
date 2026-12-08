using MachineTest.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MachineTest.Api.Data.Configurations;

public sealed class AuditLogConfiguration : BaseEntityConfiguration<AuditLog>
{
    public override void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        base.Configure(builder);
        builder.Property(log => log.EntityName).HasMaxLength(200).IsRequired();
        builder.Property(log => log.EntityId).HasMaxLength(100).IsRequired();
        builder.Property(log => log.Action).HasMaxLength(30).IsRequired();
        builder.Property(log => log.UserId).HasMaxLength(200);
        builder.Property(log => log.OccurredAtUtc).HasPrecision(3).IsRequired();
        builder.Property(log => log.ChangesJson).HasColumnType("nvarchar(max)").IsRequired();
    }
}
