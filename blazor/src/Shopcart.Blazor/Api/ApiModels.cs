namespace Shopcart.Blazor.Api;

// Mirrors the API's DTOs (camelCase JSON). Fields the UI never reads, such as Version, are left out.

public enum OrderStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Cancelled = 4
}

public sealed record PagedResult<T>(List<T> Items, int Page, int PageSize, int? TotalCount);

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
    string ETag,
    List<OrderItemDto> Items);

public sealed record OrderLine(Guid ProductId, int Quantity);

public sealed record OrderRequest(List<OrderLine> Items, string? Notes);

public sealed record ProductDto(
    Guid Id,
    string Sku,
    string Name,
    string Description,
    decimal Price,
    int StockQuantity,
    bool IsActive,
    int UnitsSold,
    int ReservedUnits,
    string ETag);

public sealed record ProductRequest(string Sku, string Name, string Description, decimal Price, int StockQuantity, bool IsActive);

public sealed record UserDto(
    Guid Id,
    string UserName,
    string? Email,
    List<string> Roles,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    int OrderCount,
    int PendingOrderCount,
    decimal TotalSpent,
    DateTimeOffset? LastOrderAtUtc);

public sealed record CreateUserRequest(string UserName, string Email, string Password, string Role);

public sealed record UpdateUserRequest(string Email, string Role, bool IsActive);

public sealed record StatusCount(OrderStatus Status, int Count, decimal Amount);
public sealed record TopProduct(Guid ProductId, string Sku, string Name, int UnitsSold, decimal Revenue);
public sealed record TopCustomer(Guid CustomerId, string UserName, int ApprovedOrders, decimal TotalSpent);
public sealed record LowStockProduct(Guid ProductId, string Sku, string Name, int StockQuantity);

public sealed record DashboardDto(
    List<StatusCount> Orders,
    decimal ApprovedRevenue,
    int ActiveProducts,
    int Customers,
    List<TopProduct> TopProducts,
    List<TopCustomer> TopCustomers,
    List<LowStockProduct> LowStock);

public sealed record TokenResponse(string AccessToken, DateTimeOffset ExpiresAtUtc);

public static class OrderStatusText
{
    public static string Label(OrderStatus status) => status switch
    {
        OrderStatus.Pending => "Pending",
        OrderStatus.Approved => "Approved",
        OrderStatus.Rejected => "Rejected",
        OrderStatus.Cancelled => "Cancelled",
        _ => "Unknown"
    };

    public static string Tone(OrderStatus status) => status switch
    {
        OrderStatus.Approved => "mint",
        OrderStatus.Pending => "peach",
        OrderStatus.Rejected => "coral",
        _ => ""
    };
}
