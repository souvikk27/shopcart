using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shopcart.Mvc.Api;
using Shopcart.Mvc.Infrastructure;
using Shopcart.Mvc.Models;

namespace Shopcart.Mvc.Controllers;

[Authorize(Roles = "Customer")]
public sealed class ShopController(ApiClient api, CartStore carts) : AppController(api)
{
    [HttpGet("/shop")]
    public async Task<IActionResult> Index(string? search)
    {
        IReadOnlyList<ProductDto> products = [];
        string? error = null;
        try
        {
            products = (await Api.GetAsync<PagedResult<ProductDto>>("/api/v1/products?" + ApiClient.Query(
                ("page", 1), ("pageSize", 100), ("sort", "name"), ("direction", "asc"), ("search", search?.Trim())))).Items;
        }
        catch (ApiException exception)
        {
            error = exception.Message;
        }

        return View(new ShopPage
        {
            Products = products,
            LoadError = error,
            Search = search ?? "",
            Cart = carts.Get(SessionId),
            Notes = TempData["Notes"] as string ?? "",
            CheckoutError = TempData["CheckoutError"] as string,
            StockRefreshed = TempData["StockRefreshed"] is true
        });
    }

    [HttpPost("/shop/add")]
    public async Task<IActionResult> Add(Guid productId, string? returnUrl)
    {
        try
        {
            // Price, name and stock come from the API, not the form.
            ProductDto product = await Api.GetAsync<ProductDto>($"/api/v1/products/{productId}");
            if (product.IsActive) carts.Add(SessionId, product);
        }
        catch (ApiException exception)
        {
            TempData["CheckoutError"] = exception.Message;
        }

        return Back(returnUrl, "/shop");
    }

    [HttpPost("/shop/quantity")]
    public IActionResult Quantity(Guid productId, int quantity, string? returnUrl)
    {
        carts.SetQuantity(SessionId, productId, quantity);
        return Back(returnUrl, "/shop");
    }

    [HttpPost("/shop/checkout")]
    public async Task<IActionResult> Checkout(string? notes, string? returnUrl)
    {
        Cart cart = carts.Get(SessionId);
        try
        {
            OrderRequest request = new(
                cart.Lines.Select(line => new OrderLine(line.ProductId, line.Quantity)).ToList(),
                string.IsNullOrWhiteSpace(notes) ? null : notes.Trim());
            OrderDto order = await Api.SendAsync<OrderDto>(HttpMethod.Post, "/api/v1/orders", request, idempotencyKey: cart.IdempotencyKey);
            carts.Clear(SessionId);
            return Redirect($"/orders/{order.Id}?placed=true");
        }
        catch (ApiException exception)
        {
            TempData["CheckoutError"] = exception.Message;
            TempData["Notes"] = notes;
            // The page reloads the catalogue anyway; say so when stock was the problem.
            TempData["StockRefreshed"] = exception.ErrorCode == "insufficient_stock";
            return Back(returnUrl, "/shop");
        }
    }
}
