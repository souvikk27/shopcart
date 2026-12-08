using Asp.Versioning;
using MachineTest.Api.Auth;
using MachineTest.Api.Common;
using MachineTest.Api.Domain;
using MachineTest.Api.Realtime;
using MachineTest.Api.Reliability;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MachineTest.Api.Features.Orders;

/// <summary>
/// Customers see and manage only their own orders. Admins see every order and approve or reject pending ones.
/// Ownership is enforced in <see cref="OrderService"/>; role gates are declared here.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/orders")]
[Authorize]
public sealed class OrdersController(OrderService orderService, IOrderNotificationService notificationService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<OrderDto>>> List([FromQuery] OrderListRequest request, CancellationToken cancellationToken)
    {
        return Ok(await orderService.ListAsync(request, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        OrderDto? order = await orderService.GetAsync(id, cancellationToken);
        if (order is null)
        {
            return this.ToProblem([Errors.NotFound("Order")]);
        }

        Response.Headers.ETag = order.ETag;
        return Request.Headers.IfNoneMatch.Any(value => value == order.ETag)
            ? StatusCode(StatusCodes.Status304NotModified)
            : Ok(order);
    }

    /// <summary>Places an order for the selected products. Requires an Idempotency-Key header; stock is reserved atomically.</summary>
    [HttpPost]
    [Authorize(Roles = AppRoles.Customer)]
    [Idempotent]
    [EnableRateLimiting("Api")]
    public async Task<ActionResult<OrderDto>> Place(PlaceOrderRequest request, CancellationToken cancellationToken)
    {
        Result<OrderDto> result = await orderService.PlaceAsync(request, cancellationToken);
        if (!result.IsSuccess)
        {
            return this.ToProblem(result.Errors);
        }

        await notificationService.NotifyChangedAsync(result.Value!, cancellationToken);
        Response.Headers.ETag = result.Value!.ETag;
        return CreatedAtAction(nameof(Get), new { id = result.Value.Id, version = "1" }, result.Value);
    }

    /// <summary>Changes the lines of your own pending order. Requires If-Match.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = AppRoles.Customer)]
    [EnableRateLimiting("Api")]
    public Task<ActionResult<OrderDto>> Update(Guid id, UpdateOrderRequest request, CancellationToken cancellationToken)
    {
        return NotifyAsync(orderService.UpdateAsync(id, request, Request.Headers.IfMatch.ToString(), cancellationToken), cancellationToken);
    }

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = AppRoles.Admin)]
    [EnableRateLimiting("Api")]
    public Task<ActionResult<OrderDto>> Approve(Guid id, CancellationToken cancellationToken)
    {
        return NotifyAsync(orderService.ApproveAsync(id, Request.Headers.IfMatch.ToString(), cancellationToken), cancellationToken);
    }

    [HttpPost("{id:guid}/reject")]
    [Authorize(Roles = AppRoles.Admin)]
    [EnableRateLimiting("Api")]
    public Task<ActionResult<OrderDto>> Reject(Guid id, RejectOrderRequest request, CancellationToken cancellationToken)
    {
        return NotifyAsync(orderService.RejectAsync(id, request, Request.Headers.IfMatch.ToString(), cancellationToken), cancellationToken);
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = AppRoles.Customer)]
    [EnableRateLimiting("Api")]
    public Task<ActionResult<OrderDto>> Cancel(Guid id, CancellationToken cancellationToken)
    {
        return NotifyAsync(orderService.CancelAsync(id, Request.Headers.IfMatch.ToString(), cancellationToken), cancellationToken);
    }

    /// <summary>Soft-deletes an order that is not approved (owner or admin). Requires If-Match.</summary>
    [HttpDelete("{id:guid}")]
    [EnableRateLimiting("Api")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        Result<Guid> result = await orderService.DeleteAsync(id, Request.Headers.IfMatch.ToString(), cancellationToken);
        if (!result.IsSuccess)
        {
            return this.ToProblem(result.Errors);
        }

        await notificationService.NotifyDeletedAsync(id, result.Value, cancellationToken);
        return NoContent();
    }

    private async Task<ActionResult<OrderDto>> NotifyAsync(Task<Result<OrderDto>> operation, CancellationToken cancellationToken)
    {
        Result<OrderDto> result = await operation;
        if (result.IsSuccess)
        {
            await notificationService.NotifyChangedAsync(result.Value!, cancellationToken);
        }

        return this.ToActionResult(result);
    }
}
