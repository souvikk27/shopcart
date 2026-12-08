using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shopcart.Mvc.Api;
using Shopcart.Mvc.Infrastructure;
using Shopcart.Mvc.Models;

namespace Shopcart.Mvc.Controllers;

public sealed class OrdersController(ApiClient api) : AppController(api)
{
    private const string CatalogueQuery = "/api/v1/products?page=1&pageSize=100&sort=name&direction=asc";

    [HttpGet("/orders")]
    public async Task<IActionResult> Index()
    {
        int status = Request.Query.Int("status", 0);
        OrderStatus? filter = status is >= 1 and <= 4 ? (OrderStatus)status : null;
        ListState<OrderDto> list = await LoadListAsync<OrderDto>("/api/v1/orders", "createdAt", "desc", ("status", (int?)filter));
        if (PastLastPage(list) is string last) return Redirect(last);
        return View(new OrdersPage { List = list, Status = filter, IsAdmin = IsAdmin, IsCustomer = User.IsInRole("Customer") });
    }

    [HttpGet("/orders/{id:guid}")]
    public async Task<IActionResult> Details(Guid id, bool placed, bool reject)
    {
        OrderDto? order = null;
        string? error = null;
        try
        {
            order = await Api.GetAsync<OrderDto>($"/api/v1/orders/{id}");
        }
        catch (ApiException exception)
        {
            error = exception.Message;
        }

        return View(new OrderDetailsPage
        {
            Order = order,
            LoadError = error,
            UserId = UserId,
            IsAdmin = IsAdmin,
            Placed = placed,
            Rejecting = reject && IsAdmin,
            ActionError = TempData["ActionError"] as string,
            Conflict = TempData["Conflict"] is true
        });
    }

    [HttpPost("/orders/{id:guid}/{verb:regex(^(approve|reject|cancel|delete)$)}")]
    public async Task<IActionResult> Act(Guid id, string verb, string eTag, string? reason)
    {
        if (verb == "reject" && string.IsNullOrWhiteSpace(reason)) return Redirect($"/orders/{id}?reject=true");
        try
        {
            if (verb == "delete")
            {
                await Api.SendAsync(HttpMethod.Delete, $"/api/v1/orders/{id}", ifMatch: eTag);
                return Redirect("/orders");
            }

            object? body = verb == "reject" ? new { reason = reason!.Trim() } : null;
            await Api.SendAsync<OrderDto>(HttpMethod.Post, $"/api/v1/orders/{id}/{verb}", body, eTag);
        }
        catch (ApiException exception)
        {
            // The details page always shows the latest version, so after a conflict the user decides with current data.
            TempData["ActionError"] = exception.Message;
            TempData["Conflict"] = exception.IsConflict;
        }

        return Redirect($"/orders/{id}");
    }

    [Authorize(Roles = "Customer")]
    [HttpGet("/orders/{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id)
    {
        OrderEditPage page = new();
        await LoadForEditAsync(id, page);
        if (page.Order is not null)
        {
            page.Lines = page.Order.Items.Select(item => new EditLine { ProductId = item.ProductId.ToString(), Quantity = item.Quantity }).ToList();
            page.Notes = page.Order.Notes ?? "";
        }

        return View(page);
    }

    /// <summary>One form, several buttons: add a line, remove a line, reload the latest version, or save.</summary>
    [Authorize(Roles = "Customer")]
    [HttpPost("/orders/{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, List<EditLine>? lines, string? notes, string? eTag, string command)
    {
        OrderEditPage page = new() { Lines = lines ?? [], Notes = notes ?? "" };
        await LoadForEditAsync(id, page);
        if (page.Order is null) return View(page);

        if (command == "add") page.Lines.Add(new EditLine());
        else if (command.StartsWith("remove:", StringComparison.Ordinal) && int.TryParse(command[7..], out int index) && index < page.Lines.Count && page.Lines.Count > 1)
            page.Lines.RemoveAt(index);
        else if (command == "latest") return Redirect($"/orders/{id}/edit");
        else if (command == "save")
        {
            page.Validate = true;
            if (!page.IsValid) return View(page);
            try
            {
                OrderRequest request = new(
                    page.Lines.Select(line => new OrderLine(Guid.Parse(line.ProductId), line.Quantity!.Value)).ToList(),
                    string.IsNullOrWhiteSpace(page.Notes) ? null : page.Notes.Trim());
                // The ETag the form was opened with: a change in between is a conflict, not a silent overwrite.
                await Api.SendAsync<OrderDto>(HttpMethod.Put, $"/api/v1/orders/{id}", request, eTag ?? page.Order.ETag);
                return Redirect($"/orders/{id}");
            }
            catch (ApiException exception)
            {
                page.SaveError = exception;
            }
        }

        ModelState.Clear();
        ViewData["ETag"] = eTag;
        return View(page);
    }

    private async Task LoadForEditAsync(Guid id, OrderEditPage page)
    {
        try
        {
            page.Order = await Api.GetAsync<OrderDto>($"/api/v1/orders/{id}");
            page.Catalogue = (await Api.GetAsync<PagedResult<ProductDto>>(CatalogueQuery)).Items;
        }
        catch (ApiException exception)
        {
            page.LoadError = exception.Message;
        }
    }
}
