using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shopcart.Mvc.Api;
using Shopcart.Mvc.Infrastructure;
using Shopcart.Mvc.Models;

namespace Shopcart.Mvc.Controllers;

[Authorize(Roles = "Admin")]
public sealed class ProductsController(ApiClient api) : AppController(api)
{
    /// <summary>The list; "?new=true" or "?edit={id}" also opens the product dialog over it.</summary>
    [HttpGet("/products")]
    public async Task<IActionResult> Index(Guid? edit, bool @new)
    {
        ProductForm? editor = @new ? new ProductForm() : null;
        string? error = null;
        if (edit is Guid id)
        {
            try
            {
                editor = ProductForm.From(await Api.GetAsync<ProductDto>($"/api/v1/products/{id}"));
            }
            catch (ApiException exception)
            {
                error = exception.Message;
            }
        }

        return await RenderAsync(editor, null, error);
    }

    /// <summary>The dialog posts to the list's own URL, so a validation error re-renders the same view with the dialog open.</summary>
    [HttpPost("/products")]
    public async Task<IActionResult> Save([Bind(Prefix = "Editor")] ProductForm form, string? command)
    {
        if (command == "latest" && form.Id is Guid latestId)
        {
            // Keep the admin's other edits; take the stock and version the server has now.
            ProductDto latest = await Api.GetAsync<ProductDto>($"/api/v1/products/{latestId}");
            ModelState.Clear();
            form.StockQuantity = latest.StockQuantity;
            form.ETag = latest.ETag;
            return await RenderAsync(form, null, null);
        }

        if (!ModelState.IsValid) return await RenderAsync(form, null, null);
        try
        {
            ProductRequest request = new(form.Sku, form.Name, form.Description ?? "", form.Price!.Value, form.StockQuantity!.Value, form.IsActive);
            if (form.Id is Guid id) await Api.SendAsync<ProductDto>(HttpMethod.Put, $"/api/v1/products/{id}", request, form.ETag);
            else await Api.SendAsync<ProductDto>(HttpMethod.Post, "/api/v1/products", request);
            return Redirect(Request.With());
        }
        catch (ApiException exception)
        {
            return await RenderAsync(form, exception, null);
        }
    }

    [HttpPost("/products/{id:guid}/delete")]
    public async Task<IActionResult> Delete(Guid id, string eTag, string? returnUrl)
    {
        try
        {
            await Api.SendAsync(HttpMethod.Delete, $"/api/v1/products/{id}", ifMatch: eTag);
        }
        catch (ApiException exception)
        {
            TempData["RemoveError"] = exception.Message;
        }

        return Back(returnUrl, "/products");
    }

    private async Task<IActionResult> RenderAsync(ProductForm? editor, ApiException? editorError, string? removeError)
    {
        string? status = Request.Query.OneOf("status", "Active", "Inactive");
        string? stock = Request.Query.OneOf("stock", "InStock", "Low", "SoldOut");
        ListState<ProductDto> list = await LoadListAsync<ProductDto>("/api/v1/products", "name", "asc",
            ("includeInactive", true), ("status", status), ("stock", stock));
        if (editor is null && PastLastPage(list) is string last) return Redirect(last);
        return View("Index", new ProductsPage
        {
            List = list,
            Status = status,
            Stock = stock,
            RemoveError = removeError ?? TempData["RemoveError"] as string,
            Editor = editor,
            EditorTitle = editor?.Id is null ? "New product" : $"Edit {editor.Name}",
            EditorError = editorError
        });
    }
}
