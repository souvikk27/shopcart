using MachineTest.Api.Features.Orders;
using Microsoft.AspNetCore.SignalR;

namespace MachineTest.Api.Realtime;

public interface IOrderNotificationService
{
    Task NotifyChangedAsync(OrderDto order, CancellationToken cancellationToken);
    Task NotifyDeletedAsync(Guid orderId, Guid customerId, CancellationToken cancellationToken);
}

public sealed class OrderNotificationService(IHubContext<OrdersHub, IOrdersClient> hubContext) : IOrderNotificationService
{
    // TRADE-OFF: notify after SaveChanges and accept at-most-once delivery; reconnecting clients refetch state.
    // This prevents holding a database transaction open while a WebSocket or backplane is slow.
    public Task NotifyChangedAsync(OrderDto order, CancellationToken cancellationToken)
    {
        return Task.WhenAll(
            hubContext.Clients.User(order.CustomerId.ToString("D")).OrderChanged(order),
            hubContext.Clients.Group(OrdersHub.AdminsGroup).OrderChanged(order));
    }

    public Task NotifyDeletedAsync(Guid orderId, Guid customerId, CancellationToken cancellationToken)
    {
        return Task.WhenAll(
            hubContext.Clients.User(customerId.ToString("D")).OrderDeleted(orderId),
            hubContext.Clients.Group(OrdersHub.AdminsGroup).OrderDeleted(orderId));
    }
}
