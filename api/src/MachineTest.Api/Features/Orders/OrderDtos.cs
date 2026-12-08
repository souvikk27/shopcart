using MachineTest.Api.Common;
using MachineTest.Api.Domain;

namespace MachineTest.Api.Features.Orders;

public sealed record OrderLineRequest(Guid ProductId, int Quantity);
public sealed record PlaceOrderRequest(IReadOnlyList<OrderLineRequest> Items, string? Notes = null);
public sealed record UpdateOrderRequest(IReadOnlyList<OrderLineRequest> Items, string? Notes = null);
public sealed record RejectOrderRequest(string Reason);

public sealed record OrderListRequest(
    int Page = 1,
    int PageSize = 20,
    OrderStatus? Status = null,
    Guid? CustomerId = null,
    string? Search = null,
    string Sort = "createdAt",
    string Direction = "desc")
{
    public int SafePage => Math.Max(Page, 1);
    public int SafePageSize => Math.Clamp(PageSize, 1, 100);
}

public sealed record OrderItemDto(Guid ProductId, string Sku, string Description, int Quantity, decimal UnitPrice, decimal LineTotal);

public sealed record OrderDto(
    Guid Id,
    string Number,
    OrderStatus Status,
    decimal TotalAmount,
    string? Notes,
    Guid CustomerId,
    string CustomerName,
    string? CustomerEmail,
    DateTimeOffset CreatedAtUtc,
    string? DecidedByName,
    DateTimeOffset? DecidedAtUtc,
    string? RejectionReason,
    string Version,
    string ETag,
    IReadOnlyList<OrderItemDto> Items) : IHasETag;
