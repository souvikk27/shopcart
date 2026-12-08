using System.Linq.Expressions;
using MachineTest.Api.Auth;
using MachineTest.Api.Common;
using MachineTest.Api.Data;
using MachineTest.Api.Domain;
using MachineTest.Api.Reliability;
using Microsoft.EntityFrameworkCore;

namespace MachineTest.Api.Features.Orders;

/// <summary>
/// Order workflow: customers place, edit and cancel their own pending orders; admins approve or reject them.
/// Stock is reserved atomically when an order is placed and released when it is rejected, cancelled or deleted,
/// so a product can never be oversold however many customers check out at once.
/// </summary>
public sealed class OrderService(
    AppDbContext dbContext,
    ITransactionRunner transactions,
    ICurrentUserService currentUser,
    TimeProvider timeProvider)
{
    private const string ConcurrencyCode = "concurrency_conflict";
    private static readonly ResultError Concurrency = new(ConcurrencyCode, "The order was changed by another request.");

    private bool IsAdmin => currentUser.Roles.Contains(AppRoles.Admin);
    private Guid CurrentUserId => Guid.TryParse(currentUser.UserId, out Guid id) ? id : Guid.Empty;

    public async Task<PagedResult<OrderDto>> ListAsync(OrderListRequest request, CancellationToken cancellationToken)
    {
        IQueryable<Order> query = Visible();
        if (request.Status is OrderStatus status)
        {
            query = query.Where(order => order.Status == status);
        }

        if (IsAdmin && request.CustomerId is Guid customerId)
        {
            query = query.Where(order => order.CustomerId == customerId);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            string term = request.Search.Trim();
            query = query.Where(order =>
                order.Number.Contains(term)
                || order.Customer.UserName!.Contains(term)
                || order.Items.Any(item => item.Sku.Contains(term) || item.Description.Contains(term)));
        }

        bool ascending = request.Direction.Equals("asc", StringComparison.OrdinalIgnoreCase);
        query = request.Sort.ToLowerInvariant() switch
        {
            "number" => ascending ? query.OrderBy(order => order.Number) : query.OrderByDescending(order => order.Number),
            "total" => ascending ? query.OrderBy(order => order.TotalAmount) : query.OrderByDescending(order => order.TotalAmount),
            "status" => ascending ? query.OrderBy(order => order.Status) : query.OrderByDescending(order => order.Status),
            "customer" => ascending ? query.OrderBy(order => order.Customer.UserName) : query.OrderByDescending(order => order.Customer.UserName),
            _ => ascending ? query.OrderBy(order => order.CreatedAtUtc) : query.OrderByDescending(order => order.CreatedAtUtc)
        };

        int total = await query.CountAsync(cancellationToken);
        List<OrderDto> items = await ((IOrderedQueryable<Order>)query).ThenBy(order => order.Id)
            .Skip((request.SafePage - 1) * request.SafePageSize)
            .Take(request.SafePageSize)
            .Select(Projection)
            .ToListAsync(cancellationToken);
        return new PagedResult<OrderDto>(items, request.SafePage, request.SafePageSize, total, null);
    }

    public Task<OrderDto?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        return Visible().Where(order => order.Id == id).Select(Projection).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<Result<OrderDto>> PlaceAsync(PlaceOrderRequest request, CancellationToken cancellationToken)
    {
        Guid customerId = CurrentUserId;
        Result<Guid> placed = await transactions.ExecuteAsync(async context =>
        {
            List<Guid> productIds = request.Items.Select(line => line.ProductId).ToList();
            Dictionary<Guid, Product> products = await context.Products.AsNoTracking()
                .Where(product => productIds.Contains(product.Id) && product.IsActive)
                .ToDictionaryAsync(product => product.Id, cancellationToken);

            // Reserve in a fixed (product id) order so two orders touching the same products always lock
            // rows in the same sequence. That avoids deadlocks; the rare one left is retried by EnableRetryOnFailure.
            foreach (OrderLineRequest line in request.Items.OrderBy(line => line.ProductId))
            {
                if (!products.TryGetValue(line.ProductId, out Product? product))
                {
                    return Result.Failure<Guid>(Errors.ProductUnavailable(line.ProductId));
                }

                if (!await StockLedger.TryReserveAsync(context, product.Id, line.Quantity, cancellationToken))
                {
                    // Returning a failure rolls back the reservations already made for earlier lines.
                    return Result.Failure<Guid>(Errors.InsufficientStock(product.Sku, line.Quantity));
                }
            }

            Order order = new()
            {
                Number = NewOrderNumber(),
                CustomerId = customerId,
                Notes = Normalize(request.Notes),
                Status = OrderStatus.Pending,
                Items = request.Items.Select(line => Snapshot(products[line.ProductId], line.Quantity)).ToList()
            };
            order.TotalAmount = order.Items.Sum(item => item.Quantity * item.UnitPrice);
            context.Orders.Add(order);
            await context.SaveChangesAsync(cancellationToken);
            return Result.Success(order.Id);
        }, cancellationToken);

        return await ReadBackAsync(placed, cancellationToken);
    }

    public async Task<Result<OrderDto>> UpdateAsync(Guid id, UpdateOrderRequest request, string? ifMatch, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ifMatch))
        {
            return Result.Failure<OrderDto>(Errors.PreconditionRequired());
        }

        Guid me = CurrentUserId;
        Result<Guid> updated = await transactions.ExecuteAsync(async context =>
        {
            Order? order = await context.Orders.Include(entity => entity.Items).SingleOrDefaultAsync(entity => entity.Id == id, cancellationToken);
            if (order is null || (order.CustomerId != me && !IsAdmin))
            {
                return Result.Failure<Guid>(Errors.NotFound("Order"));
            }

            if (order.CustomerId != me)
            {
                return Result.Failure<Guid>(Errors.Forbidden("Only the customer who placed an order can change its lines. Admins approve or reject."));
            }

            if (order.Status != OrderStatus.Pending)
            {
                return Result.Failure<Guid>(Errors.InvalidState($"Only pending orders can be changed; this order is {order.Status}."));
            }

            if (!ETag.Matches(ifMatch, order.Version))
            {
                return Result.Failure<Guid>(Concurrency);
            }

            context.Entry(order).Property(entity => entity.Version).OriginalValue = Convert.FromBase64String(ifMatch.Trim().Trim('"'));
            Dictionary<Guid, OrderItem> current = order.Items.ToDictionary(item => item.ProductId);
            Dictionary<Guid, int> wanted = request.Items.ToDictionary(line => line.ProductId, line => line.Quantity);
            List<Guid> added = wanted.Keys.Except(current.Keys).ToList();
            Dictionary<Guid, Product> newProducts = await context.Products.AsNoTracking()
                .Where(product => added.Contains(product.Id) && product.IsActive)
                .ToDictionaryAsync(product => product.Id, cancellationToken);

            // Move only the difference per product, in a fixed order, inside this transaction.
            foreach (Guid productId in current.Keys.Union(wanted.Keys).Order())
            {
                int delta = wanted.GetValueOrDefault(productId) - (current.TryGetValue(productId, out OrderItem? existing) ? existing.Quantity : 0);
                if (delta > 0)
                {
                    if (existing is null && !newProducts.ContainsKey(productId))
                    {
                        return Result.Failure<Guid>(Errors.ProductUnavailable(productId));
                    }

                    if (!await StockLedger.TryReserveAsync(context, productId, delta, cancellationToken))
                    {
                        string sku = existing?.Sku ?? newProducts[productId].Sku;
                        return Result.Failure<Guid>(Errors.InsufficientStock(sku, wanted[productId]));
                    }
                }
                else if (delta < 0)
                {
                    await StockLedger.ReleaseAsync(context, productId, -delta, cancellationToken);
                }
            }

            // Lines are edited in place (not cleared and re-added), so the unique (OrderId, Sku) index is never violated mid-save.
            foreach (OrderItem item in current.Values)
            {
                if (wanted.TryGetValue(item.ProductId, out int quantity))
                {
                    item.Quantity = quantity;
                }
                else
                {
                    context.OrderItems.Remove(item);
                }
            }

            foreach (Guid productId in added)
            {
                order.Items.Add(Snapshot(newProducts[productId], wanted[productId]));
            }

            order.Notes = Normalize(request.Notes);
            order.TotalAmount = order.Items.Where(item => wanted.ContainsKey(item.ProductId)).Sum(item => item.Quantity * item.UnitPrice);

            // Always issue an UPDATE on the order row, so its row version is checked even when only lines changed.
            context.Entry(order).Property(entity => entity.TotalAmount).IsModified = true;
            return await SaveAsync(context, order.Id, cancellationToken);
        }, cancellationToken);

        return await ReadBackAsync(updated, cancellationToken, id);
    }

    public Task<Result<OrderDto>> ApproveAsync(Guid id, string? ifMatch, CancellationToken cancellationToken)
    {
        Guid me = CurrentUserId;
        return TransitionAsync(id, ifMatch, releaseStock: false,
            authorize: _ => IsAdmin ? null : Errors.Forbidden("Only admins can approve orders."),
            apply: order =>
            {
                order.Status = OrderStatus.Approved;
                order.DecidedById = me;
                order.DecidedAtUtc = timeProvider.GetUtcNow();
            },
            cancellationToken);
    }

    public Task<Result<OrderDto>> RejectAsync(Guid id, RejectOrderRequest request, string? ifMatch, CancellationToken cancellationToken)
    {
        Guid me = CurrentUserId;
        return TransitionAsync(id, ifMatch, releaseStock: true,
            authorize: _ => IsAdmin ? null : Errors.Forbidden("Only admins can reject orders."),
            apply: order =>
            {
                order.Status = OrderStatus.Rejected;
                order.RejectionReason = request.Reason.Trim();
                order.DecidedById = me;
                order.DecidedAtUtc = timeProvider.GetUtcNow();
            },
            cancellationToken);
    }

    public Task<Result<OrderDto>> CancelAsync(Guid id, string? ifMatch, CancellationToken cancellationToken)
    {
        Guid me = CurrentUserId;
        return TransitionAsync(id, ifMatch, releaseStock: true,
            authorize: order => order.CustomerId == me ? null : Errors.Forbidden("Only the customer who placed an order can cancel it. Admins reject instead."),
            apply: order =>
            {
                order.Status = OrderStatus.Cancelled;
                order.DecidedAtUtc = timeProvider.GetUtcNow();
            },
            cancellationToken);
    }

    /// <summary>Soft-deletes an order that is not approved. Deleting a pending order cancels it first and releases its stock.</summary>
    public async Task<Result<Guid>> DeleteAsync(Guid id, string? ifMatch, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ifMatch))
        {
            return Result.Failure<Guid>(Errors.PreconditionRequired());
        }

        Guid me = CurrentUserId;
        Result<Guid> deleted = await transactions.ExecuteAsync(async context =>
        {
            Order? order = await context.Orders.Include(entity => entity.Items).SingleOrDefaultAsync(entity => entity.Id == id, cancellationToken);
            if (order is null || (order.CustomerId != me && !IsAdmin))
            {
                return Result.Failure<Guid>(Errors.NotFound("Order"));
            }

            if (order.Status == OrderStatus.Approved)
            {
                return Result.Failure<Guid>(Errors.InvalidState("Approved orders are kept for history and cannot be deleted."));
            }

            if (!ETag.Matches(ifMatch, order.Version))
            {
                return Result.Failure<Guid>(Concurrency);
            }

            context.Entry(order).Property(entity => entity.Version).OriginalValue = Convert.FromBase64String(ifMatch.Trim().Trim('"'));
            bool releaseStock = order.HoldsStock;
            if (order.Status == OrderStatus.Pending)
            {
                order.Status = OrderStatus.Cancelled;
            }

            context.OrderItems.RemoveRange(order.Items);
            context.Orders.Remove(order);
            Result<Guid> saved = await SaveAsync(context, order.Id, cancellationToken);
            if (saved.IsSuccess && releaseStock)
            {
                await ReleaseAllAsync(context, order, cancellationToken);
            }

            return saved.IsSuccess ? Result.Success(order.CustomerId) : saved;
        }, cancellationToken);

        if (!deleted.IsSuccess && deleted.Errors[0].Code == ConcurrencyCode)
        {
            throw new ConcurrencyConflictException(await GetAsync(id, cancellationToken));
        }

        return deleted;
    }

    private async Task<Result<OrderDto>> TransitionAsync(
        Guid id,
        string? ifMatch,
        bool releaseStock,
        Func<Order, ResultError?> authorize,
        Action<Order> apply,
        CancellationToken cancellationToken)
    {
        Guid me = CurrentUserId;
        Result<Guid> changed = await transactions.ExecuteAsync(async context =>
        {
            Order? order = await context.Orders.Include(entity => entity.Items).SingleOrDefaultAsync(entity => entity.Id == id, cancellationToken);
            if (order is null || (order.CustomerId != me && !IsAdmin))
            {
                return Result.Failure<Guid>(Errors.NotFound("Order"));
            }

            if (authorize(order) is ResultError denied)
            {
                return Result.Failure<Guid>(denied);
            }

            if (order.Status != OrderStatus.Pending)
            {
                return Result.Failure<Guid>(Errors.InvalidState($"This order is already {order.Status}."));
            }

            if (!string.IsNullOrWhiteSpace(ifMatch))
            {
                if (!ETag.Matches(ifMatch, order.Version))
                {
                    return Result.Failure<Guid>(Concurrency);
                }

                context.Entry(order).Property(entity => entity.Version).OriginalValue = Convert.FromBase64String(ifMatch.Trim().Trim('"'));
            }

            // Even without If-Match the row version read above is the concurrency token: if another admin
            // decided the order (or the customer cancelled it) since then, SaveChanges fails and nothing is applied twice.
            apply(order);
            Result<Guid> saved = await SaveAsync(context, order.Id, cancellationToken);
            if (saved.IsSuccess && releaseStock)
            {
                await ReleaseAllAsync(context, order, cancellationToken);
            }

            return saved;
        }, cancellationToken);

        return await ReadBackAsync(changed, cancellationToken, id);
    }

    private static async Task ReleaseAllAsync(AppDbContext context, Order order, CancellationToken cancellationToken)
    {
        foreach (OrderItem item in order.Items.OrderBy(item => item.ProductId))
        {
            await StockLedger.ReleaseAsync(context, item.ProductId, item.Quantity, cancellationToken);
        }
    }

    private static async Task<Result<Guid>> SaveAsync(AppDbContext context, Guid orderId, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return Result.Success(orderId);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Report as a failure rather than throwing, so the transaction (and any stock it moved) rolls back
            // before the current values are read on another connection.
            return Result.Failure<Guid>(Concurrency);
        }
    }

    private async Task<Result<OrderDto>> ReadBackAsync(Result<Guid> result, CancellationToken cancellationToken, Guid? conflictId = null)
    {
        if (result.IsSuccess)
        {
            return Result.Success((await GetAsync(result.Value, cancellationToken))!);
        }

        if (result.Errors[0].Code == ConcurrencyCode && conflictId is Guid id)
        {
            throw new ConcurrencyConflictException(await GetAsync(id, cancellationToken));
        }

        return Result.Failure<OrderDto>([.. result.Errors]);
    }

    private IQueryable<Order> Visible()
    {
        IQueryable<Order> query = dbContext.Orders.AsNoTracking();
        if (!IsAdmin)
        {
            Guid me = CurrentUserId;
            query = query.Where(order => order.CustomerId == me);
        }

        return query;
    }

    private static OrderItem Snapshot(Product product, int quantity) => new()
    {
        ProductId = product.Id,
        Sku = product.Sku,
        Description = product.Name,
        Quantity = quantity,
        UnitPrice = product.Price
    };

    private static string NewOrderNumber() => $"ORD-{Guid.NewGuid():N}"[..16].ToUpperInvariant();

    private static string? Normalize(string? notes) => string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

    // Joins Orders -> Users (customer and approver) and Orders -> OrderItems in one SQL query.
    private static readonly Expression<Func<Order, OrderDto>> Projection = order => new OrderDto(
        order.Id,
        order.Number,
        order.Status,
        order.TotalAmount,
        order.Notes,
        order.CustomerId,
        order.Customer.UserName ?? string.Empty,
        order.Customer.Email,
        order.CreatedAtUtc,
        order.DecidedBy != null ? order.DecidedBy.UserName : null,
        order.DecidedAtUtc,
        order.RejectionReason,
        Convert.ToBase64String(order.Version),
        "\"" + Convert.ToBase64String(order.Version) + "\"",
        order.Items
            .Where(item => !item.IsDeleted)
            .OrderBy(item => item.Sku)
            .Select(item => new OrderItemDto(item.ProductId, item.Sku, item.Description, item.Quantity, item.UnitPrice, item.Quantity * item.UnitPrice))
            .ToList());
}
