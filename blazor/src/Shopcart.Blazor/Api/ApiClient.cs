using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Shopcart.Blazor.Auth;

namespace Shopcart.Blazor.Api;

/// <summary>
/// Calls the API as the signed-in user of this circuit. The access token comes from <see cref="SessionStore"/>, which
/// refreshes it shortly before it expires; a 401 triggers one forced refresh and a retry, like the React client.
/// </summary>
public sealed class ApiClient(
    IHttpClientFactory httpClientFactory,
    SessionStore sessions,
    AuthenticationStateProvider authenticationState,
    NavigationManager navigation)
{
    public const string HttpClientName = "api";
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<T> GetAsync<T>(string path) => SendAsync<T>(HttpMethod.Get, path);

    public Task SendAsync(HttpMethod method, string path, object? body = null, string? ifMatch = null) =>
        SendAsync<object>(method, path, body, ifMatch);

    public async Task<T> SendAsync<T>(HttpMethod method, string path, object? body = null, string? ifMatch = null, string? idempotencyKey = null)
    {
        string sessionId = await SessionIdAsync();
        string? rejected = null;
        while (true)
        {
            string token = await sessions.GetAccessTokenAsync(sessionId, rejected) ?? throw SignedOut();
            using HttpRequestMessage request = new(method, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (ifMatch is not null) request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
            if (idempotencyKey is not null) request.Headers.Add("Idempotency-Key", idempotencyKey);
            if (body is not null) request.Content = JsonContent.Create(body, options: Json);

            using HttpResponseMessage response = await SendRawAsync(httpClientFactory.CreateClient(HttpClientName), request);
            if (response.StatusCode == HttpStatusCode.Unauthorized && rejected is null)
            {
                rejected = token;
                continue;
            }

            if (!response.IsSuccessStatusCode) throw await ToExceptionAsync(response);
            if (response.StatusCode == HttpStatusCode.NoContent || typeof(T) == typeof(object)) return default!;
            return (await response.Content.ReadFromJsonAsync<T>(Json))!;
        }
    }

    /// <summary>Token for the realtime connection; null once the session has ended.</summary>
    public async Task<string?> AccessTokenAsync() => await sessions.GetAccessTokenAsync(await SessionIdAsync());

    /// <summary>Builds a query string, skipping null and empty values.</summary>
    public static string Query(params (string Key, object? Value)[] pairs) => string.Join("&", pairs
        .Select(pair => (pair.Key, Value: Convert.ToString(pair.Value, CultureInfo.InvariantCulture)))
        .Where(pair => !string.IsNullOrEmpty(pair.Value))
        .Select(pair => $"{pair.Key}={Uri.EscapeDataString(pair.Value!)}"));

    internal static async Task<HttpResponseMessage> SendRawAsync(HttpClient client, HttpRequestMessage request)
    {
        try
        {
            return await client.SendAsync(request);
        }
        catch (HttpRequestException)
        {
            throw new ApiException(0);
        }
    }

    internal static async Task<ApiException> ToExceptionAsync(HttpResponseMessage response)
    {
        JsonElement problem = default;
        try
        {
            problem = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        }
        catch (JsonException)
        {
            // Not a problem+json body: the status code alone describes the failure.
        }

        int? retryAfter = (int?)response.Headers.RetryAfter?.Delta?.TotalSeconds;
        return new ApiException((int)response.StatusCode, problem, retryAfter);
    }

    private async Task<string> SessionIdAsync() =>
        SessionStore.SessionId((await authenticationState.GetAuthenticationStateAsync()).User) ?? throw SignedOut();

    // The refresh token was rejected (signed out elsewhere, deactivated, role changed). Reloading lets the cookie
    // handler drop the now-empty session and show the sign-in page.
    private ApiException SignedOut()
    {
        navigation.NavigateTo("/login", forceLoad: true);
        return new ApiException(401, JsonSerializer.SerializeToElement(new { title = "Your session has ended. Sign in again." }));
    }
}
