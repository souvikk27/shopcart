using MachineTest.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MachineTest.Api.Features.Auth;

public sealed record LoginRequest(string UserName, string Password);
public sealed record RegisterRequest(string UserName, string Email, string Password, string TenantId = "demo-tenant");
/// <summary>The refresh token is never in the body: it is set as an HttpOnly cookie that scripts cannot read.</summary>
public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAtUtc);

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    UserManager<User> userManager,
    RoleManager<Role> roleManager,
    IRefreshTokenService refreshTokenService) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthStrict")]
    public async Task<ActionResult<LoginResponse>> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        User user = new()
        {
            Id = Guid.NewGuid(),
            UserName = request.UserName,
            Email = request.Email,
            TenantId = request.TenantId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        IdentityResult created = await userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Registration failed.",
                Extensions = { ["errorCode"] = "identity.validation", ["errors"] = created.Errors.Select(error => error.Description).ToArray() }
            });
        }

        // Self-registration always creates a customer; admins are created by other admins.
        await EnsureRoleAsync(AppRoles.Customer);
        await userManager.AddToRoleAsync(user, AppRoles.Customer);
        AuthTokens tokens = await refreshTokenService.IssueAsync(user, [AppRoles.Customer], cancellationToken);
        return SignedIn(tokens);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthStrict")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        User? user = await userManager.FindByNameAsync(request.UserName);
        if (user is null || !await userManager.CheckPasswordAsync(user, request.Password))
        {
            return Unauthorized(new ProblemDetails { Status = StatusCodes.Status401Unauthorized, Title = "Invalid credentials.", Extensions = { ["errorCode"] = "auth.invalid_credentials", ["traceId"] = HttpContext.TraceIdentifier, ["errors"] = Array.Empty<string>() } });
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails { Status = StatusCodes.Status403Forbidden, Title = "Account disabled.", Detail = "This account has been deactivated by an administrator.", Extensions = { ["errorCode"] = "auth.account_disabled", ["traceId"] = HttpContext.TraceIdentifier, ["errors"] = Array.Empty<string>() } });
        }

        IList<string> roles = await userManager.GetRolesAsync(user);
        AuthTokens tokens = await refreshTokenService.IssueAsync(user, roles, cancellationToken);
        return SignedIn(tokens);
    }

    /// <summary>
    /// Exchanges the refresh cookie for a new access token and rotates the cookie. The SPA calls this on page load,
    /// so a reload keeps the session even though the access token only lives in memory.
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthRefresh")]
    public async Task<ActionResult<LoginResponse>> Refresh(CancellationToken cancellationToken)
    {
        if (!RefreshCookie.HasCsrfHeader(Request))
        {
            return RefreshCookie.CsrfRejected(this);
        }

        string? raw = RefreshCookie.Read(Request);
        AuthTokens? tokens = raw is null ? null : await refreshTokenService.RotateAsync(raw, cancellationToken);
        if (tokens is null)
        {
            RefreshCookie.Clear(Request, Response);
            return Unauthorized(new ProblemDetails { Status = StatusCodes.Status401Unauthorized, Title = "Session expired.", Extensions = { ["errorCode"] = "auth.session_expired", ["traceId"] = HttpContext.TraceIdentifier, ["errors"] = Array.Empty<string>() } });
        }

        return SignedIn(tokens);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthRefresh")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (!RefreshCookie.HasCsrfHeader(Request))
        {
            return RefreshCookie.CsrfRejected(this);
        }

        if (RefreshCookie.Read(Request) is string raw)
        {
            await refreshTokenService.RevokeFamilyAsync(raw, cancellationToken);
        }

        RefreshCookie.Clear(Request, Response);
        return NoContent();
    }

    private OkObjectResult SignedIn(AuthTokens tokens)
    {
        RefreshCookie.Write(Request, Response, tokens.RefreshToken, tokens.RefreshExpiresAtUtc);
        return Ok(new LoginResponse(tokens.AccessToken.Value, tokens.AccessToken.ExpiresAtUtc));
    }

    private async Task EnsureRoleAsync(string roleName)
    {
        if (!await roleManager.RoleExistsAsync(roleName))
        {
            IdentityResult result = await roleManager.CreateAsync(new Role { Id = Guid.NewGuid(), Name = roleName, NormalizedName = roleName.ToUpperInvariant() });
            result.ThrowIfFailed();
        }
    }
}

internal static class IdentityResultExtensions
{
    public static void ThrowIfFailed(this IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(error => error.Description)));
        }
    }
}
