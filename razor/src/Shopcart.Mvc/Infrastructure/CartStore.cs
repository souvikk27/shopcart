using System.Collections.Concurrent;
using Shopcart.Mvc.Api;

namespace Shopcart.Mvc.Infrastructure;

public sealed record CartLine(Guid ProductId, string Sku, string Name, decimal Price, int Quantity, int Available);

public sealed record Cart(IReadOnlyList<CartLine> Lines, string IdempotencyKey)
{
    public static readonly Cart Empty = new([], Guid.NewGuid().ToString());

    public decimal Total => Lines.Sum(line => line.Price * line.Quantity);
    public int Count => Lines.Sum(line => line.Quantity);
    public int QuantityOf(Guid productId) => Lines.FirstOrDefault(line => line.ProductId == productId)?.Quantity ?? 0;
}

/// <summary>
/// Carts live on the server, keyed by sign-in session, so every tab of the browser shares one cart.
/// Any change gets a new idempotency key: a retried checkout of the same cart replays instead of ordering twice.
/// </summary>
// ponytail: in memory like SessionStore; a restart empties carts.
public sealed class CartStore
{
    private readonly ConcurrentDictionary<string, Cart> carts = new();

    public Cart Get(string? sessionId) => sessionId is not null && carts.TryGetValue(sessionId, out Cart? cart) ? cart : Cart.Empty;

    public void Add(string sessionId, ProductDto product) => Update(sessionId, lines =>
    {
        CartLine? existing = lines.FirstOrDefault(line => line.ProductId == product.Id);
        if (existing is null && product.StockQuantity <= 0) return [.. lines];
        return existing is null
            ? [.. lines, new CartLine(product.Id, product.Sku, product.Name, product.Price, Math.Min(1, product.StockQuantity), product.StockQuantity)]
            : lines.Select(line => line.ProductId == product.Id
                ? line with { Available = product.StockQuantity, Quantity = Math.Min(line.Quantity + 1, product.StockQuantity) }
                : line).Where(line => line.Quantity > 0).ToList();
    });

    public void SetQuantity(string sessionId, Guid productId, int quantity) => Update(sessionId, lines => lines
        .Select(line => line.ProductId == productId ? line with { Quantity = Math.Clamp(quantity, 0, line.Available) } : line)
        .Where(line => line.Quantity > 0)
        .ToList());

    public void Clear(string? sessionId)
    {
        if (sessionId is not null) carts.TryRemove(sessionId, out _);
    }

    private void Update(string sessionId, Func<IReadOnlyList<CartLine>, List<CartLine>> change) =>
        carts.AddOrUpdate(sessionId,
            _ => new Cart(change([]), Guid.NewGuid().ToString()),
            (_, cart) => new Cart(change(cart.Lines), Guid.NewGuid().ToString()));
}
