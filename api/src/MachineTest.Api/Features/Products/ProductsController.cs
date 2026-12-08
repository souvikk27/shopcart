using Asp.Versioning;
using MachineTest.Api.Auth;
using MachineTest.Api.Common;
using MachineTest.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MachineTest.Api.Features.Products;

/// <summary>Catalogue. Any signed-in user can browse active products; only admins can manage them.</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/products")]
[Authorize]
public sealed class ProductsController(ProductService productService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductDto>>> List([FromQuery] ProductListRequest request, CancellationToken cancellationToken)
    {
        return Ok(await productService.ListAsync(request, User.IsInRole(AppRoles.Admin), cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProductDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        ProductDto? product = await productService.GetAsync(id, cancellationToken);
        if (product is null || (!product.IsActive && !User.IsInRole(AppRoles.Admin)))
        {
            return this.ToProblem([Errors.NotFound("Product")]);
        }

        Response.Headers.ETag = product.ETag;
        return Ok(product);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [EnableRateLimiting("Api")]
    public async Task<ActionResult<ProductDto>> Create(ProductRequest request, CancellationToken cancellationToken)
    {
        Result<ProductDto> result = await productService.CreateAsync(request, cancellationToken);
        if (!result.IsSuccess)
        {
            return this.ToProblem(result.Errors);
        }

        Response.Headers.ETag = result.Value!.ETag;
        return CreatedAtAction(nameof(Get), new { id = result.Value.Id, version = "1" }, result.Value);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = AppRoles.Admin)]
    [EnableRateLimiting("Api")]
    public async Task<ActionResult<ProductDto>> Update(Guid id, ProductRequest request, CancellationToken cancellationToken)
    {
        return this.ToActionResult(await productService.UpdateAsync(id, request, Request.Headers.IfMatch.ToString(), cancellationToken));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = AppRoles.Admin)]
    [EnableRateLimiting("Api")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        Result<bool> result = await productService.DeleteAsync(id, Request.Headers.IfMatch.ToString(), cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Errors);
    }
}
