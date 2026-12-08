using Shopcart.Blazor.Api;

namespace Shopcart.Blazor.State;

public sealed record CartLine(Guid ProductId, string Sku, string Name, decimal Price, int Quantity, int Available);

/// <summary>The shopping cart of one browser tab (Blazor circuit). Like the React cart, a page reload empties it.</summary>
public sealed class CartState
{
    private List<CartLine> lines = [];

    public event Action? Changed;

    public IReadOnlyList<CartLine> Lines => lines;
    public decimal Total => lines.Sum(line => line.Price * line.Quantity);
    public int Count => lines.Sum(line => line.Quantity);

    /// <summary>Stable while the cart is unchanged, so a retried checkout replays instead of ordering twice.</summary>
    public string IdempotencyKey { get; private set; } = Guid.NewGuid().ToString();

    public int QuantityOf(Guid productId) => lines.FirstOrDefault(line => line.ProductId == productId)?.Quantity ?? 0;

    public void Add(ProductDto product)
    {
        CartLine? existing = lines.FirstOrDefault(line => line.ProductId == product.Id);
        Set(existing is null
            ? [.. lines, new CartLine(product.Id, product.Sku, product.Name, product.Price, Math.Min(1, product.StockQuantity), product.StockQuantity)]
            : lines.Select(line => line.ProductId == product.Id
                ? line with { Available = product.StockQuantity, Quantity = Math.Min(line.Quantity + 1, product.StockQuantity) }
                : line).ToList());
    }

    public void SetQuantity(Guid productId, int quantity) => Set(lines
        .Select(line => line.ProductId == productId ? line with { Quantity = Math.Max(0, quantity) } : line)
        .Where(line => line.Quantity > 0)
        .ToList());

    public void Remove(Guid productId) => Set(lines.Where(line => line.ProductId != productId).ToList());

    public void Clear() => Set([]);

    // Any change to the cart is a different request, so it gets a new idempotency key.
    private void Set(List<CartLine> next)
    {
        lines = next;
        IdempotencyKey = Guid.NewGuid().ToString();
        Changed?.Invoke();
    }
}
