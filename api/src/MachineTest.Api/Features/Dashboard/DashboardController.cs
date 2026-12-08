using Asp.Versioning;
using MachineTest.Api.Auth;
using MachineTest.Api.Data;
using MachineTest.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MachineTest.Api.Features.Dashboard;

public sealed record StatusCount(OrderStatus Status, int Count, decimal Amount);
public sealed record TopProduct(Guid ProductId, string Sku, string Name, int UnitsSold, decimal Revenue);
public sealed record TopCustomer(Guid CustomerId, string UserName, int ApprovedOrders, decimal TotalSpent);
public sealed record LowStockProduct(Guid ProductId, string Sku, string Name, int StockQuantity);
public sealed record DashboardDto(
    IReadOnlyList<StatusCount> Orders,
    decimal ApprovedRevenue,
    int ActiveProducts,
    int Customers,
    IReadOnlyList<TopProduct> TopProducts,
    IReadOnlyList<TopCustomer> TopCustomers,
    IReadOnlyList<LowStockProduct> LowStock);

[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/dashboard")]
[Authorize(Roles = AppRoles.Admin)]
public sealed class DashboardController(AppDbContext dbContext) : ControllerBase
{
    private const int LowStockThreshold = 5;

    [HttpGet]
    public async Task<ActionResult<DashboardDto>> Get(CancellationToken cancellationToken)
    {
        List<StatusCount> byStatus = await dbContext.Orders.AsNoTracking()
            .GroupBy(order => order.Status)
            .Select(group => new StatusCount(group.Key, group.Count(), group.Sum(order => order.TotalAmount)))
            .ToListAsync(cancellationToken);

        // OrderItems JOIN Orders (approved only) GROUP BY product.
        List<TopProduct> topProducts = await dbContext.OrderItems.AsNoTracking()
            .Where(item => item.Order.Status == OrderStatus.Approved)
            .GroupBy(item => new { item.ProductId, item.Product.Sku, item.Product.Name })
            .OrderByDescending(group => group.Sum(item => item.Quantity * item.UnitPrice))
            .Take(5)
            .Select(group => new TopProduct(group.Key.ProductId, group.Key.Sku, group.Key.Name, group.Sum(item => item.Quantity), group.Sum(item => item.Quantity * item.UnitPrice)))
            .ToListAsync(cancellationToken);

        // Orders (approved) JOIN Users GROUP BY customer.
        List<TopCustomer> topCustomers = await dbContext.Orders.AsNoTracking()
            .Where(order => order.Status == OrderStatus.Approved)
            .GroupBy(order => new { order.CustomerId, order.Customer.UserName })
            .OrderByDescending(group => group.Sum(order => order.TotalAmount))
            .Take(5)
            .Select(group => new TopCustomer(group.Key.CustomerId, group.Key.UserName ?? string.Empty, group.Count(), group.Sum(order => order.TotalAmount)))
            .ToListAsync(cancellationToken);

        List<LowStockProduct> lowStock = await dbContext.Products.AsNoTracking()
            .Where(product => product.IsActive && product.StockQuantity <= LowStockThreshold)
            .OrderBy(product => product.StockQuantity).ThenBy(product => product.Name)
            .Take(10)
            .Select(product => new LowStockProduct(product.Id, product.Sku, product.Name, product.StockQuantity))
            .ToListAsync(cancellationToken);

        string customerRole = AppRoles.Customer.ToUpperInvariant();
        int customers = await dbContext.UserRoles.CountAsync(link => dbContext.Roles.Any(role => role.Id == link.RoleId && role.NormalizedName == customerRole), cancellationToken);
        int activeProducts = await dbContext.Products.CountAsync(product => product.IsActive, cancellationToken);

        return Ok(new DashboardDto(
            byStatus,
            byStatus.Where(row => row.Status == OrderStatus.Approved).Sum(row => row.Amount),
            activeProducts,
            customers,
            topProducts,
            topCustomers,
            lowStock));
    }
}
