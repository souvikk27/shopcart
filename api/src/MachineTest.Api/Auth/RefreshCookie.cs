using MachineTest.Api.Common;
using Microsoft.AspNetCore.Mvc;

namespace MachineTest.Api.Auth;

/// <summary>
/// The refresh token lives only in an HttpOnly cookie, so injected script can steal at most a 15-minute access token,
/// never the 30-day session.
/// <list type="bullet">
/// <item>HttpOnly: unreadable from JavaScript.</item>
/// <item>SameSite=Strict: never sent on cross-site requests. localhost:5173 and localhost:5000 are the same site, as are
/// an app and API on sibling subdomains. A UI on a different registrable domain needs SameSite=None + Secure.</item>
/// <item>Path=/api/v1/auth: not attached to ordinary API calls, which authenticate with the bearer token.</item>
/// <item>Secure whenever the request is HTTPS.</item>
/// </list>
/// Refresh and logout also require the <see cref="CsrfHeader"/> header. A custom header forces a CORS preflight,
/// which only the configured UI origins pass, so another origin on the same site cannot trigger them either.
/// </summary>
public static class RefreshCookie
{
    public const string Name = "shopcart_refresh";
    public const string CsrfHeader = "X-Requested-With";
    private const string Path = "/api/v1/auth";

    public static string? Read(HttpRequest request) =>
        request.Cookies.TryGetValue(Name, out string? value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    public static void Write(HttpRequest request, HttpResponse response, string token, DateTimeOffset expiresAtUtc)
    {
        response.Cookies.Append(Name, token, Options(request, expiresAtUtc));
        response.Headers.CacheControl = "no-store";
    }

    public static void Clear(HttpRequest request, HttpResponse response)
    {
        response.Cookies.Delete(Name, Options(request, null));
    }

    public static bool HasCsrfHeader(HttpRequest request) => !string.IsNullOrWhiteSpace(request.Headers[CsrfHeader]);

    public static ObjectResult CsrfRejected(ControllerBase controller)
    {
        Microsoft.AspNetCore.Mvc.ProblemDetails problem = ProblemDetailsFactory.Create(
            controller.HttpContext, StatusCodes.Status403Forbidden, "auth.csrf_header_missing", $"The {CsrfHeader} header is required.");
        return new ObjectResult(problem) { StatusCode = StatusCodes.Status403Forbidden };
    }

    private static CookieOptions Options(HttpRequest request, DateTimeOffset? expiresAtUtc) => new()
    {
        HttpOnly = true,
        Secure = request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expiresAtUtc,
        IsEssential = true
    };
}
