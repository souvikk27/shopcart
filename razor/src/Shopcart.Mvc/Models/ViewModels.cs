using System.ComponentModel.DataAnnotations;
using Shopcart.Mvc.Api;
using Shopcart.Mvc.Infrastructure;

namespace Shopcart.Mvc.Models;

/// <summary>What every list page shares: the rows, the paging state, the sort and the search box.</summary>
public sealed record ListState<T>(
    IReadOnlyList<T> Items, int Total, int Page, int PageSize, string Sort, string Order, string Search, string? Error)
{
    public bool Loaded => Error is null;
}

public sealed record PagerModel(int Page, int PageSize, int Total, string ItemLabel);

public sealed record SortHeader(string Column, string Label, string Sort, string Order, string NextOrder);

public sealed class OrdersPage
{
    public required ListState<OrderDto> List { get; init; }
    public OrderStatus? Status { get; init; }
    public bool IsAdmin { get; init; }
    public bool IsCustomer { get; init; }
}

public sealed class OrderDetailsPage
{
    public OrderDto? Order { get; init; }
    public string? LoadError { get; init; }
    public Guid UserId { get; init; }
    public bool IsAdmin { get; init; }
    public bool Placed { get; init; }
    public bool Rejecting { get; init; }
    public string? ActionError { get; init; }
    public bool Conflict { get; init; }
}

public sealed class EditLine
{
    public string ProductId { get; set; } = "";
    public int? Quantity { get; set; } = 1;
}

public sealed class OrderEditPage
{
    public OrderDto? Order { get; set; }
    public List<ProductDto> Catalogue { get; set; } = [];
    public string? LoadError { get; set; }
    public List<EditLine> Lines { get; set; } = [];
    public string Notes { get; set; } = "";
    public bool Validate { get; set; }
    public ApiException? SaveError { get; set; }

    // Units this order already holds come back to the customer if they keep the line, so they count as available.
    public int AvailableFor(Guid productId) =>
        (Catalogue.FirstOrDefault(product => product.Id == productId)?.StockQuantity ?? 0)
        + (Order?.Items.FirstOrDefault(item => item.ProductId == productId)?.Quantity ?? 0);

    public decimal PriceFor(Guid productId) =>
        Order?.Items.FirstOrDefault(item => item.ProductId == productId)?.UnitPrice
        ?? Catalogue.FirstOrDefault(product => product.Id == productId)?.Price
        ?? 0;

    public decimal Total => Lines.Sum(line => Guid.TryParse(line.ProductId, out Guid id) ? PriceFor(id) * (line.Quantity ?? 0) : 0);

    // Lines for products that were since deactivated stay editable (quantity down or remove).
    public IEnumerable<(Guid Id, string Label)> Options() =>
        Catalogue.Select(product => (product.Id, $"{product.Name} ({product.Sku})"))
            .Concat((Order?.Items ?? [])
                .Where(item => Catalogue.All(product => product.Id != item.ProductId))
                .Select(item => (item.ProductId, $"{item.Description} ({item.Sku}, no longer sold)")));

    // Mirrors the API's UpdateOrderRequestValidator.
    public static string? LineError(EditLine line) =>
        string.IsNullOrEmpty(line.ProductId) ? "Choose a product"
        : line.Quantity is null ? "Enter a quantity"
        : line.Quantity is < 1 or > 1000 ? "Quantity must be between 1 and 1000"
        : null;

    public string? ItemsError() =>
        Lines.Count == 0 ? "An order needs at least one line"
        : Lines.Count > 100 ? "An order can have at most 100 lines"
        : Lines.Where(line => line.ProductId != "").GroupBy(line => line.ProductId).Any(group => group.Count() > 1) ? "Each product may appear only once"
        : null;

    public bool IsValid => ItemsError() is null && Lines.All(line => LineError(line) is null);
}

public sealed class ShopPage
{
    public IReadOnlyList<ProductDto> Products { get; init; } = [];
    public string? LoadError { get; init; }
    public string Search { get; init; } = "";
    public Cart Cart { get; init; } = Cart.Empty;
    public string Notes { get; init; } = "";
    public string? CheckoutError { get; init; }
    public bool StockRefreshed { get; init; }
}

/// <summary>Mirrors the API's ProductRequestValidator.</summary>
public sealed class ProductForm
{
    private string sku = "";
    private string name = "";

    public Guid? Id { get; set; }
    public string? ETag { get; set; }

    [Required(ErrorMessage = "SKU is required"), MaxLength(80, ErrorMessage = "At most 80 characters"),
     RegularExpression("^[A-Za-z0-9_-]+$", ErrorMessage = "Letters, digits, '-' and '_' only")]
    public string Sku { get => sku; set => sku = value?.Trim() ?? ""; }

    [Required(ErrorMessage = "Name is required"), MaxLength(200, ErrorMessage = "At most 200 characters")]
    public string Name { get => name; set => name = value?.Trim() ?? ""; }

    [MaxLength(1000, ErrorMessage = "At most 1000 characters")]
    public string? Description { get; set; } = "";

    [Required(ErrorMessage = "Enter a price"), Range(typeof(decimal), "0", "1000000", ErrorMessage = "Between 0 and 1,000,000")]
    public decimal? Price { get; set; } = 0;

    [Required(ErrorMessage = "Enter a stock level"), Range(0, 1_000_000, ErrorMessage = "Between 0 and 1,000,000")]
    public int? StockQuantity { get; set; } = 0;

    public bool IsActive { get; set; } = true;

    public static ProductForm From(ProductDto product) => new()
    {
        Id = product.Id, ETag = product.ETag, Sku = product.Sku, Name = product.Name, Description = product.Description,
        Price = product.Price, StockQuantity = product.StockQuantity, IsActive = product.IsActive
    };
}

public sealed class ProductsPage
{
    public required ListState<ProductDto> List { get; init; }
    public string? Status { get; init; }
    public string? Stock { get; init; }
    public string? RemoveError { get; init; }
    public ProductForm? Editor { get; init; }
    public string? EditorTitle { get; init; }
    public ApiException? EditorError { get; init; }
}

/// <summary>Mirrors the API's CreateUserRequestValidator and Identity's password rules.</summary>
public sealed class UserCreateForm : IValidatableObject
{
    private string userName = "";

    [Required(ErrorMessage = "User name is required"), MaxLength(64, ErrorMessage = "At most 64 characters"),
     RegularExpression("^[A-Za-z0-9._-]+$", ErrorMessage = "Letters, digits, '.', '_' and '-' only")]
    public string UserName { get => userName; set => userName = value?.Trim() ?? ""; }

    [Required(ErrorMessage = "Enter a valid email"), EmailAddress(ErrorMessage = "Enter a valid email")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "At least 8 characters"), MinLength(8, ErrorMessage = "At least 8 characters")]
    public string Password { get; set; } = "";

    public string Role { get; set; } = "Customer";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Password.Any(char.IsDigit)) yield return new ValidationResult("Include a digit", [nameof(Password)]);
        if (!Password.Any(char.IsUpper)) yield return new ValidationResult("Include an uppercase letter", [nameof(Password)]);
        if (!Password.Any(char.IsLower)) yield return new ValidationResult("Include a lowercase letter", [nameof(Password)]);
    }
}

public sealed class UserEditForm
{
    public Guid Id { get; set; }
    public string UserName { get; set; } = "";

    [Required(ErrorMessage = "Enter a valid email"), EmailAddress(ErrorMessage = "Enter a valid email")]
    public string Email { get; set; } = "";

    public string Role { get; set; } = "Customer";
    public bool IsActive { get; set; }
}

public sealed class UsersPage
{
    public required ListState<UserDto> List { get; init; }
    public string? Role { get; init; }
    public string? Status { get; init; }
    public string? Activity { get; init; }
    public Guid MyId { get; init; }
    public string? RemoveError { get; init; }
    public UserCreateForm? Creating { get; init; }
    public UserEditForm? Editing { get; init; }
    public string? EditorError { get; init; }
}

public sealed class LoginForm
{
    [Required(ErrorMessage = "Username is required")] public string UserName { get; set; } = "";
    [Required(ErrorMessage = "Password is required")] public string Password { get; set; } = "";
}

public sealed class RegisterForm
{
    [Required(ErrorMessage = "Username is required"), MinLength(3, ErrorMessage = "At least 3 characters")]
    public string UserName { get; set; } = "";

    [Required(ErrorMessage = "Enter a valid email"), EmailAddress(ErrorMessage = "Enter a valid email")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Password is required"), MinLength(8, ErrorMessage = "At least 8 characters")]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Tenant is required")] public string TenantId { get; set; } = "demo-tenant";
}
