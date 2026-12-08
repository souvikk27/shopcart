using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.Net.Http.Headers;
using Shopcart.Blazor.Api;

namespace Shopcart.Blazor.Auth;

/// <summary>
/// Holds each signed-in browser session's API tokens on the server. The browser only gets an opaque session id
/// inside this app's cookie, so neither the access token nor the refresh token ever reaches it.
/// The API rotates the refresh token on every refresh; one lock per session makes sure only one refresh is in
/// flight, because a second refresh with the old token would be rejected.
/// </summary>
// ponytail: in-memory, so restarting this app signs everyone out; move to IDistributedCache to survive restarts or scale out.
public sealed class SessionStore(IHttpClientFactory httpClientFactory, TimeProvider timeProvider, ILogger<SessionStore> logger)
{
    public const string SessionClaim = "sid";
    private const string RefreshCookieName = "shopcart_refresh";
    private const string CsrfHeader = "X-Requested-With";
    private static readonly TimeSpan RenewBefore = TimeSpan.FromSeconds(60);
    private readonly ConcurrentDictionary<string, Session> sessions = new();

    public static string? SessionId(ClaimsPrincipal? user) => user?.FindFirst(SessionClaim)?.Value;

    public bool Exists(string? sessionId) => sessionId is not null && sessions.ContainsKey(sessionId);

    /// <summary>Calls login or register and returns the cookie principal for the new session.</summary>
    public async Task<ClaimsPrincipal> SignInAsync(string path, object body)
    {
        RemoveExpired();
        using HttpRequestMessage request = new(HttpMethod.Post, path) { Content = JsonContent.Create(body, options: ApiClient.Json) };
        using HttpResponseMessage response = await ApiClient.SendRawAsync(Client(), request);
        if (!response.IsSuccessStatusCode) throw await ApiClient.ToExceptionAsync(response);

        Tokens tokens = await ReadTokensAsync(response) ?? throw new InvalidOperationException("The API did not issue a refresh cookie.");
        string sessionId = Guid.NewGuid().ToString("N");
        sessions[sessionId] = new Session(tokens);
        return CreatePrincipal(sessionId, tokens.AccessToken);
    }

    /// <summary>
    /// A valid access token for the session, refreshed when it is about to expire or when the API just rejected
    /// <paramref name="rejected"/>. Null when the session is gone or the API refused to refresh it.
    /// </summary>
    public async Task<string?> GetAccessTokenAsync(string sessionId, string? rejected = null)
    {
        if (!sessions.TryGetValue(sessionId, out Session? session)) return null;
        bool Usable() => session.Tokens.AccessToken != rejected && session.Tokens.AccessExpiresAt - RenewBefore > timeProvider.GetUtcNow();
        if (Usable()) return session.Tokens.AccessToken;

        await session.Lock.WaitAsync();
        try
        {
            // Another circuit of the same browser session may have refreshed while this one waited.
            if (Usable()) return session.Tokens.AccessToken;

            using HttpRequestMessage request = new(HttpMethod.Post, "/api/v1/auth/refresh");
            request.Headers.Add(HeaderNames.Cookie, $"{RefreshCookieName}={session.Tokens.RefreshToken}");
            request.Headers.Add(CsrfHeader, "shopcart-blazor");
            using HttpResponseMessage response = await ApiClient.SendRawAsync(Client(), request);
            if (response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
            {
                logger.LogInformation("Refresh rejected ({Status}); ending session.", (int)response.StatusCode);
                sessions.TryRemove(sessionId, out _);
                return null;
            }

            // Anything else (429, 5xx) is temporary: keep the session so the user is not signed out by a blip.
            if (!response.IsSuccessStatusCode) throw await ApiClient.ToExceptionAsync(response);
            session.Tokens = await ReadTokensAsync(response) ?? session.Tokens;
            return session.Tokens.AccessToken;
        }
        finally
        {
            session.Lock.Release();
        }
    }

    /// <summary>Ends the session here and revokes it at the API. Other tabs on the same session are signed out too.</summary>
    public async Task SignOutAsync(string? sessionId)
    {
        if (sessionId is null || !sessions.TryRemove(sessionId, out Session? session)) return;
        try
        {
            using HttpRequestMessage request = new(HttpMethod.Post, "/api/v1/auth/logout");
            request.Headers.Add(HeaderNames.Cookie, $"{RefreshCookieName}={session.Tokens.RefreshToken}");
            request.Headers.Add(CsrfHeader, "shopcart-blazor");
            using HttpResponseMessage _ = await ApiClient.SendRawAsync(Client(), request);
        }
        catch (ApiException exception)
        {
            // The local session is gone either way; the API token expires on its own.
            logger.LogWarning(exception, "API logout failed.");
        }
    }

    /// <summary>Cookie claims for display and route guards. The API re-checks roles on every call.</summary>
    internal static ClaimsPrincipal CreatePrincipal(string sessionId, string accessToken)
    {
        string payload = accessToken.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
        using JsonDocument claims = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
        JsonElement root = claims.RootElement;
        string Text(string name) => root.TryGetProperty(name, out JsonElement value) ? value.ToString() : "";

        List<Claim> list =
        [
            new(SessionClaim, sessionId),
            new("sub", Text("sub")),
            new("name", Text("name") is { Length: > 0 } name ? name : "User")
        ];
        if (root.TryGetProperty(ClaimTypes.Role, out JsonElement roles) || root.TryGetProperty("role", out roles))
        {
            IEnumerable<string?> values = roles.ValueKind == JsonValueKind.Array ? roles.EnumerateArray().Select(role => role.GetString()) : [roles.GetString()];
            list.AddRange(values.OfType<string>().Select(role => new Claim(ClaimTypes.Role, role)));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(list, "Cookies", "name", ClaimTypes.Role));
    }

    private async Task<Tokens?> ReadTokensAsync(HttpResponseMessage response)
    {
        TokenResponse token = (await response.Content.ReadFromJsonAsync<TokenResponse>(ApiClient.Json))!;
        if (!response.Headers.TryGetValues(HeaderNames.SetCookie, out IEnumerable<string>? setCookies)) return null;
        SetCookieHeaderValue? cookie = SetCookieHeaderValue.ParseList(setCookies.ToList())
            .FirstOrDefault(value => value.Name.Equals(RefreshCookieName, StringComparison.Ordinal));
        return cookie is null
            ? null
            : new Tokens(token.AccessToken, token.ExpiresAtUtc, cookie.Value.ToString(), cookie.Expires ?? timeProvider.GetUtcNow().AddDays(30));
    }

    private void RemoveExpired()
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        foreach ((string id, Session session) in sessions)
        {
            if (session.Tokens.RefreshExpiresAt <= now) sessions.TryRemove(id, out _);
        }
    }

    private HttpClient Client() => httpClientFactory.CreateClient(ApiClient.HttpClientName);

    private sealed record Tokens(string AccessToken, DateTimeOffset AccessExpiresAt, string RefreshToken, DateTimeOffset RefreshExpiresAt);

    private sealed class Session(Tokens tokens)
    {
        public SemaphoreSlim Lock { get; } = new(1, 1);

        // Replaced as a whole, so readers never see an access token paired with another refresh token.
        public volatile Tokens Tokens = tokens;
    }
}
