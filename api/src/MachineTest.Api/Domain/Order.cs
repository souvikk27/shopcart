using MachineTest.Api.Auth;

namespace MachineTest.Api.Domain;

public enum OrderStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Cancelled = 4
}

public sealed class Order : BaseEntity, IAuditableEntity, ISoftDeletable, IHasRowVersion
{
    public string Number { get; set; } = string.Empty;
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public decimal TotalAmount { get; set; }
    public string? Notes { get; set; }
    public Guid CustomerId { get; set; }
    public User Customer { get; set; } = null!;
    public Guid? DecidedById { get; set; }
    public User? DecidedBy { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
    public byte[] Version { get; set; } = [];
    public List<OrderItem> Items { get; set; } = [];

    /// <summary>Stock is held while an order is pending or approved and released when it is rejected or cancelled.</summary>
    public bool HoldsStock => Status is OrderStatus.Pending or OrderStatus.Approved;
}

public sealed class OrderItem : BaseEntity, IAuditableEntity, ISoftDeletable
{
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    // Sku, Description and UnitPrice are a snapshot taken when the order is placed,
    // so later catalogue price or name changes never rewrite historical orders.
    public string Sku { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
    public Order Order { get; set; } = null!;
}
