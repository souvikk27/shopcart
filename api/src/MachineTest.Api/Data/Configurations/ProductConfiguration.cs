using MachineTest.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MachineTest.Api.Data.Configurations;

public sealed class ProductConfiguration : BaseEntityConfiguration<Product>
{
    public override void Configure(EntityTypeBuilder<Product> builder)
    {
        base.Configure(builder);
        builder.Property(product => product.Sku).HasMaxLength(80).IsRequired();
        builder.Property(product => product.Name).HasMaxLength(200).IsRequired();
        builder.Property(product => product.Description).HasMaxLength(1000).IsRequired();
        builder.Property(product => product.Price).HasPrecision(18, 2);
        builder.Property(product => product.Version).IsRowVersion();
        builder.HasIndex(product => product.Sku).IsUnique().HasFilter("[IsDeleted] = 0");

        // Last line of defence for the stock race: even a bug that skips the conditional
        // decrement cannot persist negative stock.
        builder.ToTable(table => table.HasCheckConstraint("CK_Products_StockQuantity_NonNegative", "[StockQuantity] >= 0"));
    }
}
