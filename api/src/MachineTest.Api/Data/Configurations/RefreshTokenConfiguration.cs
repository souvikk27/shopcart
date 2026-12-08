using MachineTest.Api.Domain;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MachineTest.Api.Data.Configurations;

public sealed class RefreshTokenConfiguration : BaseEntityConfiguration<RefreshToken>
{
    public override void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        base.Configure(builder);
        builder.Property(token => token.TokenHash).HasMaxLength(64).IsRequired();
        builder.Property(token => token.FamilyId).HasMaxLength(36).IsRequired();
        builder.Property(token => token.UserId).HasMaxLength(200).IsRequired();
        builder.Property(token => token.TenantId).HasMaxLength(200).IsRequired();
        builder.Property(token => token.ExpiresAtUtc).HasPrecision(3).IsRequired();
        builder.Property(token => token.RevokedAtUtc).HasPrecision(3);
        builder.Property(token => token.ReplacedByTokenHash).HasMaxLength(64);
        builder.HasIndex(token => token.TokenHash).IsUnique();
    }
}
