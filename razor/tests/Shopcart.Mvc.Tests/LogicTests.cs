using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Shopcart.Mvc.Api;
using Shopcart.Mvc.Auth;
using Shopcart.Mvc.Infrastructure;

namespace Shopcart.Mvc.Tests;

public sealed class PagingTests
{
    private static string Render(int current, int total) =>
        string.Join(" ", Paging.PageItems(current, total).Select(item => item == Paging.Ellipsis ? "…" : item.ToString()));

    [Theory]
    [InlineData(1, 1, "1")]
    [InlineData(5, 5, "1 2 3 4 5")]
    [InlineData(1, 6, "1 2 3 4 5 6")]
    [InlineData(1, 10, "1 2 3 4 … 10")]
    [InlineData(5, 10, "1 … 4 5 6 … 10")]
    [InlineData(6, 10, "1 … 5 6 7 … 10")]
    [InlineData(10, 10, "1 … 7 8 9 10")]
    public void Matches_the_react_pager(int current, int total, string expected) => Assert.Equal(expected, Render(current, total));

    [Fact]
    public void Always_shows_first_last_and_current_page()
    {
        for (int total = 1; total <= 30; total++)
        {
            for (int current = 1; current <= total; current++)
            {
                List<int> items = Paging.PageItems(current, total);
                Assert.Contains(1, items);
                Assert.Contains(total, items);
                Assert.Contains(current, items);
                Assert.True(items.Count <= 7);
            }
        }
    }
}

public sealed class ApiExceptionTests
{
    private static string Describe(int status, object problem) =>
        new ApiException(status, JsonSerializer.SerializeToElement(problem), null).Message;

    [Fact]
    public void Joins_validation_messages() => Assert.Equal("Too many. Bad SKU.", Describe(400, new
    {
        errorCode = "validation_failed",
        errors = new object[] { new { propertyName = "Items", errorMessage = "Too many." }, new { propertyName = "Sku", errorMessage = "Bad SKU." } }
    }));

    [Fact]
    public void Prefers_detail_then_title() => Assert.Equal("Only 1 left.", Describe(409, new { title = "Conflict", detail = "Only 1 left.", errors = new[] { new { code = "x" } } }));

    [Fact]
    public void Describes_unreachable_api() => Assert.Equal("Cannot reach the API. Check that it is running.", new ApiException(0).Message);

    [Fact]
    public void Reads_server_values_of_a_conflict()
    {
        ApiException conflict = new(409, JsonSerializer.SerializeToElement(new
        {
            errorCode = "concurrency_conflict",
            serverValues = new { id = Guid.Empty, sku = "KB-1", name = "Keyboard", description = "", price = 10m, stockQuantity = 3, isActive = true, eTag = "\"x\"" }
        }));
        Assert.Equal("concurrency_conflict", conflict.ErrorCode);
        Assert.Equal(3, conflict.ServerValues<ProductDto>()!.StockQuantity);
    }
}

public sealed class SessionPrincipalTests
{
    [Fact]
    public void Reads_display_claims_from_the_access_token()
    {
        string payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(
                """{"sub":"99999999-9999-9999-9999-999999999999","name":"admin","http://schemas.microsoft.com/ws/2008/06/identity/claims/role":["Admin","Customer"]}"""))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

        ClaimsPrincipal user = SessionStore.CreatePrincipal("session-1", $"header.{payload}.signature");

        Assert.Equal("session-1", SessionStore.SessionId(user));
        Assert.Equal("admin", user.Identity!.Name);
        Assert.True(user.IsInRole("Admin"));
        Assert.True(user.IsInRole("Customer"));
    }
}

public sealed class CartStoreTests
{
    private static ProductDto Product(Guid id, int stock) =>
        System.Text.Json.JsonSerializer.Deserialize<ProductDto>(
            $$"""{"id":"{{id}}","sku":"SKU","name":"Thing","description":"","price":2.5,"stockQuantity":{{stock}},"isActive":true}""",
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    [Fact]
    public void Quantities_stay_within_stock_and_every_change_rotates_the_key()
    {
        CartStore carts = new();
        Guid id = Guid.NewGuid();
        carts.Add("s", Product(id, 2));
        string firstKey = carts.Get("s").IdempotencyKey;
        carts.Add("s", Product(id, 2));
        carts.Add("s", Product(id, 2));
        Assert.Equal(2, carts.Get("s").QuantityOf(id));
        Assert.Equal(5m, carts.Get("s").Total);
        Assert.NotEqual(firstKey, carts.Get("s").IdempotencyKey);

        carts.SetQuantity("s", id, 99);
        Assert.Equal(2, carts.Get("s").Count);
        carts.SetQuantity("s", id, 0);
        Assert.Empty(carts.Get("s").Lines);
    }

    [Fact]
    public void A_sold_out_product_is_not_added()
    {
        CartStore carts = new();
        carts.Add("s", Product(Guid.NewGuid(), 0));
        Assert.Empty(carts.Get("s").Lines);
    }
}

public sealed class QueryLinkTests
{
    private static Microsoft.AspNetCore.Http.HttpRequest Request(string query)
    {
        Microsoft.AspNetCore.Http.DefaultHttpContext context = new();
        context.Request.Path = "/products";
        context.Request.QueryString = new Microsoft.AspNetCore.Http.QueryString(query);
        return context.Request;
    }

    [Fact]
    public void A_filter_change_resets_the_page_and_drops_dialog_flags() =>
        Assert.Equal("/products?search=a&status=Active", Request("?search=a&page=3&edit=1").With(("status", "Active")));

    [Fact]
    public void A_page_change_keeps_filters_and_empty_values_remove_keys() =>
        Assert.Equal("/products?page=2", Request("?search=a&page=3").With(("page", 2), ("search", "")));
}
