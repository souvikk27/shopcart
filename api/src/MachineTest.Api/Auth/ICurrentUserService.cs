using System.Security.Claims;

namespace MachineTest.Api.Auth;

public interface ICurrentUserService
{
    string? UserId { get; }
    string? TenantId { get; }
    IReadOnlyCollection<string> Roles { get; }
    IReadOnlyCollection<string> Permissions { get; }
    bool IsAuthenticated { get; }
}

public sealed class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public string? UserId => Principal?.FindFirst("sub")?.Value ?? Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    public string? TenantId => Principal?.FindFirst("tenant_id")?.Value;
    public IReadOnlyCollection<string> Roles => Principal?.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ToArray() ?? [];
    public IReadOnlyCollection<string> Permissions => Principal?.FindAll("permission").Select(claim => claim.Value).ToArray() ?? [];
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;
}
