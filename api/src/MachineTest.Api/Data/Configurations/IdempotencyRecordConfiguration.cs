using MachineTest.Api.Reliability;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MachineTest.Api.Data.Configurations;

public sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.HasKey(record => record.Id);
        builder.Property(record => record.Key).HasMaxLength(200).IsRequired();
        builder.Property(record => record.UserId).HasMaxLength(200).IsRequired();
        builder.Property(record => record.Route).HasMaxLength(500).IsRequired();
        builder.Property(record => record.RequestHash).HasMaxLength(64).IsRequired();
        builder.Property(record => record.ResponseBody).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(record => record.ExpiresAtUtc).HasPrecision(3).IsRequired();
        builder.HasIndex(record => new { record.Key, record.UserId, record.Route }).IsUnique();
    }
}
