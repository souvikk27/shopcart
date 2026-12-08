using MachineTest.Api.Features.Orders;

namespace MachineTest.Api.Realtime;

public interface IOrdersClient
{
    Task OrderChanged(OrderDto order);
    Task OrderDeleted(Guid orderId);
}
