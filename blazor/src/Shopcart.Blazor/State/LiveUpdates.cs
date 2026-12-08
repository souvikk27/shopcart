using Microsoft.AspNetCore.SignalR.Client;
using Shopcart.Blazor.Api;

namespace Shopcart.Blazor.State;

/// <summary>
/// One realtime connection to the API's orders hub per circuit. The server routes events itself: customers get
/// their own orders, admins get all of them. Pages listen to <see cref="Changed"/> and reload.
/// </summary>
public sealed class LiveUpdates(ApiClient api, IConfiguration configuration, ILogger<LiveUpdates> logger) : IAsyncDisposable
{
    private HubConnection? connection;
    private bool disposed;

    public string Status { get; private set; } = "disconnected";

    public event Action? StatusChanged;

    /// <summary>An order was created, changed or deleted; stock and dashboard figures may have moved with it.</summary>
    public event Action? Changed;

    public async Task StartAsync()
    {
        if (connection is not null) return;
        Uri hub = new(new Uri(configuration["Api:BaseUrl"] ?? "http://localhost:5000"), "/hubs/orders");
        connection = new HubConnectionBuilder()
            .WithUrl(hub, options => options.AccessTokenProvider = api.AccessTokenAsync)
            .WithAutomaticReconnect([TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)])
            .Build();
        connection.On<System.Text.Json.JsonElement>("OrderChanged", _ => Changed?.Invoke());
        connection.On<System.Text.Json.JsonElement>("OrderDeleted", _ => Changed?.Invoke());
        connection.Reconnecting += _ => SetStatus("connecting");
        connection.Reconnected += _ => SetStatus("connected");
        connection.Closed += async error =>
        {
            await SetStatus("disconnected");
            if (error is not null && !disposed)
            {
                await Task.Delay(TimeSpan.FromSeconds(5));
                await ConnectAsync();
            }
        };
        await ConnectAsync();
    }

    public async ValueTask DisposeAsync()
    {
        disposed = true;
        if (connection is not null) await connection.DisposeAsync();
    }

    private async Task ConnectAsync()
    {
        if (disposed || connection is null) return;
        await SetStatus("connecting");
        try
        {
            await connection.StartAsync();
            await SetStatus("connected");
        }
        catch (Exception exception) when (exception is HttpRequestException or ApiException or InvalidOperationException)
        {
            logger.LogInformation("Realtime connection failed: {Message}", exception.Message);
            await SetStatus("disconnected");
        }
    }

    private Task SetStatus(string status)
    {
        Status = status;
        StatusChanged?.Invoke();
        return Task.CompletedTask;
    }
}
