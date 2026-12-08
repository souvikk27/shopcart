using MachineTest.Api.Common;

namespace MachineTest.Api.Features.Products;

/// <summary>Admin-only status filter. Customers always see active products only.</summary>
public enum ProductStatusFilter
{
    Active = 1,
    Inactive = 2
}

public enum StockFilter
{
    InStock = 1,
    Low = 2,
    SoldOut = 3
}

public sealed record ProductRequest(string Sku, string Name, string Description, decimal Price, int StockQuantity, bool IsActive = true);

public sealed record ProductListRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool IncludeInactive = false,
    string Sort = "name",
    string Direction = "asc",
    ProductStatusFilter? Status = null,
    StockFilter? Stock = null)
{
    public const int LowStockThreshold = 5;

    public int SafePage => Math.Max(Page, 1);
    public int SafePageSize => Math.Clamp(PageSize, 1, 100);
}

/// <summary>
/// UnitsSold and ReservedUnits are aggregated from order lines joined to their orders:
/// approved orders count as sold, pending orders as reserved.
/// </summary>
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
    string Version,
    string ETag) : IHasETag;
