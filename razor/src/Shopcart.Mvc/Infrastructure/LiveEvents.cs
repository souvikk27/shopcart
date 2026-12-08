using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR.Client;
using Shopcart.Mvc.Auth;

namespace Shopcart.Mvc.Infrastructure;

/// <summary>
/// GET /live: a server-sent event stream for the open page. The server connects to the API's orders hub with the
/// session's token (which never reaches the browser) and forwards each order event; wwwroot/site.js reloads the page's data.
/// </summary>
public static class LiveEvents
{
    public static IEndpointRouteBuilder MapLiveEvents(this IEndpointRouteBuilder app)
    {
        app.MapGet("/live", (HttpContext context, SessionStore sessions, IConfiguration configuration, ILoggerFactory loggers) =>
                TypedResults.ServerSentEvents(Stream(SessionStore.SessionId(context.User)!, sessions, configuration, loggers.CreateLogger("Live"), context.RequestAborted)))
            .RequireAuthorization();
        return app;
    }

    private static async IAsyncEnumerable<SseItem<string>> Stream(
        string sessionId, SessionStore sessions, IConfiguration configuration, ILogger logger, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Channel<SseItem<string>> events = Channel.CreateUnbounded<SseItem<string>>();
        Uri hub = new(new Uri(configuration["Api:BaseUrl"] ?? "http://localhost:5000"), "/hubs/orders");
        await using HubConnection connection = new HubConnectionBuilder()
            .WithUrl(hub, options => options.AccessTokenProvider = () => sessions.GetAccessTokenAsync(sessionId))
            .WithAutomaticReconnect()
            .Build();
        connection.On<JsonElement>("OrderChanged", _ => events.Writer.TryWrite(new SseItem<string>("changed", "order")));
        connection.On<JsonElement>("OrderDeleted", _ => events.Writer.TryWrite(new SseItem<string>("deleted", "order")));
        connection.Reconnecting += _ => Status("connecting");
        connection.Reconnected += _ => Status("connected");
        Task Status(string value) => events.Writer.WriteAsync(new SseItem<string>(value, "status"), cancellationToken).AsTask();

        bool started;
        try
        {
            await connection.StartAsync(cancellationToken);
            started = true;
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException)
        {
            // Ending the stream makes EventSource show "offline" and retry on its own a few seconds later.
            logger.LogInformation("Realtime connection failed: {Message}", exception.Message);
            started = false;
        }

        if (!started) yield break;
        yield return new SseItem<string>("connected", "status");
        await foreach (SseItem<string> item in events.Reader.ReadAllAsync(cancellationToken)) yield return item;
    }
}
