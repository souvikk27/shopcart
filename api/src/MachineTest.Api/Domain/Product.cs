namespace MachineTest.Api.Domain;

public sealed class Product : BaseEntity, IAuditableEntity, ISoftDeletable, IHasRowVersion
{
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Price { get; set; }

    /// <summary>Units available to new orders. Pending and approved orders have already been subtracted.</summary>
    public int StockQuantity { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
    public byte[] Version { get; set; } = [];
}
