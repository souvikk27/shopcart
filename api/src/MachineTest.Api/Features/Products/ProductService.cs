using MachineTest.Api.Common;
using MachineTest.Api.Data;
using MachineTest.Api.Domain;
using MachineTest.Api.Reliability;
using Microsoft.EntityFrameworkCore;

namespace MachineTest.Api.Features.Products;

public sealed class ProductService(AppDbContext dbContext)
{
    public async Task<PagedResult<ProductDto>> ListAsync(ProductListRequest request, bool canSeeInactive, CancellationToken cancellationToken)
    {
        IQueryable<Product> query = dbContext.Products.AsNoTracking();
        if (!canSeeInactive)
        {
            query = query.Where(product => product.IsActive);
        }
        else if (request.Status is ProductStatusFilter status)
        {
            bool active = status == ProductStatusFilter.Active;
            query = query.Where(product => product.IsActive == active);
        }
        else if (!request.IncludeInactive)
        {
            query = query.Where(product => product.IsActive);
        }

        query = request.Stock switch
        {
            StockFilter.InStock => query.Where(product => product.StockQuantity > 0),
            StockFilter.Low => query.Where(product => product.StockQuantity > 0 && product.StockQuantity <= ProductListRequest.LowStockThreshold),
            StockFilter.SoldOut => query.Where(product => product.StockQuantity == 0),
            _ => query
        };

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            string term = request.Search.Trim();
            query = query.Where(product => product.Name.Contains(term) || product.Sku.Contains(term) || product.Description.Contains(term));
        }

        bool ascending = request.Direction.Equals("asc", StringComparison.OrdinalIgnoreCase);
        query = request.Sort.ToLowerInvariant() switch
        {
            "price" => ascending ? query.OrderBy(product => product.Price) : query.OrderByDescending(product => product.Price),
            "stock" => ascending ? query.OrderBy(product => product.StockQuantity) : query.OrderByDescending(product => product.StockQuantity),
            "sku" => ascending ? query.OrderBy(product => product.Sku) : query.OrderByDescending(product => product.Sku),
            _ => ascending ? query.OrderBy(product => product.Name) : query.OrderByDescending(product => product.Name)
        };

        int total = await query.CountAsync(cancellationToken);
        List<ProductDto> items = await Project(((IOrderedQueryable<Product>)query).ThenBy(product => product.Id)
                .Skip((request.SafePage - 1) * request.SafePageSize)
                .Take(request.SafePageSize))
            .ToListAsync(cancellationToken);
        return new PagedResult<ProductDto>(items, request.SafePage, request.SafePageSize, total, null);
    }

    public Task<ProductDto?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        return Project(dbContext.Products.AsNoTracking().Where(product => product.Id == id)).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<Result<ProductDto>> CreateAsync(ProductRequest request, CancellationToken cancellationToken)
    {
        string sku = request.Sku.Trim().ToUpperInvariant();
        if (await dbContext.Products.AnyAsync(product => product.Sku == sku, cancellationToken))
        {
            return Result.Failure<ProductDto>(Errors.Duplicate($"A product with SKU {sku} already exists."));
        }

        Product product = new();
        Apply(product, request with { Sku = sku });
        dbContext.Products.Add(product);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // The AnyAsync pre-check is only a friendly message; the filtered unique index is the real guard.
            return Result.Failure<ProductDto>(Errors.Duplicate($"A product with SKU {sku} already exists."));
        }

        return Result.Success((await GetAsync(product.Id, cancellationToken))!);
    }

    public async Task<Result<ProductDto>> UpdateAsync(Guid id, ProductRequest request, string? ifMatch, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ifMatch))
        {
            return Result.Failure<ProductDto>(Errors.PreconditionRequired());
        }

        Product? product = await dbContext.Products.SingleOrDefaultAsync(entity => entity.Id == id, cancellationToken);
        if (product is null)
        {
            return Result.Failure<ProductDto>(Errors.NotFound("Product"));
        }

        if (!ETag.Matches(ifMatch, product.Version))
        {
            throw new ConcurrencyConflictException(await GetAsync(id, cancellationToken));
        }

        string sku = request.Sku.Trim().ToUpperInvariant();
        if (sku != product.Sku && await dbContext.Products.AnyAsync(other => other.Sku == sku && other.Id != id, cancellationToken))
        {
            return Result.Failure<ProductDto>(Errors.Duplicate($"A product with SKU {sku} already exists."));
        }

        // The row version is the concurrency token, so a stock change made by an order placed since the
        // admin loaded the form is not overwritten: SaveChanges fails and the admin gets the fresh values.
        dbContext.Entry(product).Property(entity => entity.Version).OriginalValue = Convert.FromBase64String(ifMatch.Trim().Trim('"'));
        Apply(product, request with { Sku = sku });
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException(await GetAsync(id, cancellationToken));
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            return Result.Failure<ProductDto>(Errors.Duplicate($"A product with SKU {sku} already exists."));
        }

        return Result.Success((await GetAsync(id, cancellationToken))!);
    }

    public async Task<Result<bool>> DeleteAsync(Guid id, string? ifMatch, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ifMatch))
        {
            return Result.Failure<bool>(Errors.PreconditionRequired());
        }

        Product? product = await dbContext.Products.SingleOrDefaultAsync(entity => entity.Id == id, cancellationToken);
        if (product is null)
        {
            return Result.Failure<bool>(Errors.NotFound("Product"));
        }

        if (!ETag.Matches(ifMatch, product.Version))
        {
            throw new ConcurrencyConflictException(await GetAsync(id, cancellationToken));
        }

        bool hasOpenOrders = await dbContext.OrderItems.AnyAsync(item => item.ProductId == id && item.Order.Status == OrderStatus.Pending, cancellationToken);
        if (hasOpenOrders)
        {
            return Result.Failure<bool>(Errors.InvalidState("The product is on pending orders. Deactivate it instead, or decide those orders first."));
        }

        // Soft delete: the interceptor turns Remove into IsDeleted = true, so historical order lines keep their product.
        dbContext.Entry(product).Property(entity => entity.Version).OriginalValue = Convert.FromBase64String(ifMatch.Trim().Trim('"'));
        dbContext.Products.Remove(product);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException(await GetAsync(id, cancellationToken));
        }

        return Result.Success(true);
    }

    private IQueryable<ProductDto> Project(IQueryable<Product> query)
    {
        // Correlated subqueries over OrderItems -> Orders; EF translates them to a single SQL statement.
        return query.Select(product => new ProductDto(
            product.Id,
            product.Sku,
            product.Name,
            product.Description,
            product.Price,
            product.StockQuantity,
            product.IsActive,
            dbContext.OrderItems.Where(item => item.ProductId == product.Id && item.Order.Status == OrderStatus.Approved).Sum(item => (int?)item.Quantity) ?? 0,
            dbContext.OrderItems.Where(item => item.ProductId == product.Id && item.Order.Status == OrderStatus.Pending).Sum(item => (int?)item.Quantity) ?? 0,
            Convert.ToBase64String(product.Version),
            "\"" + Convert.ToBase64String(product.Version) + "\""));
    }

    private static void Apply(Product product, ProductRequest request)
    {
        product.Sku = request.Sku;
        product.Name = request.Name.Trim();
        product.Description = request.Description?.Trim() ?? string.Empty;
        product.Price = request.Price;
        product.StockQuantity = request.StockQuantity;
        product.IsActive = request.IsActive;
    }

    internal static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 };
}
