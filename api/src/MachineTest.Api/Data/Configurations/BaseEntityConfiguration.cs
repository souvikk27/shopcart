using MachineTest.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MachineTest.Api.Data.Configurations;

public abstract class BaseEntityConfiguration<TEntity> : IEntityTypeConfiguration<TEntity>
    where TEntity : BaseEntity
{
    public virtual void Configure(EntityTypeBuilder<TEntity> builder)
    {
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.CreatedAtUtc).HasPrecision(3).IsRequired();
        builder.Property(entity => entity.CreatedBy).HasMaxLength(200);
        builder.Property(entity => entity.UpdatedAtUtc).HasPrecision(3);
        builder.Property(entity => entity.UpdatedBy).HasMaxLength(200);
    }
}
