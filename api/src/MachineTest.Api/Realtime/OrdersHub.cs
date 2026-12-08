using MachineTest.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace MachineTest.Api.Realtime;

/// <summary>
/// Clients never choose their own groups. Customers receive events through Clients.User (their "sub" claim);
/// admins are put in the admins group by the server when they connect.
/// </summary>
[Authorize]
public sealed class OrdersHub : Hub<IOrdersClient>
{
    public const string AdminsGroup = "admins";

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.IsInRole(AppRoles.Admin) == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, AdminsGroup);
        }

        await base.OnConnectedAsync();
    }
}

public sealed class SubClaimUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) => connection.User?.FindFirst("sub")?.Value;
}
