using Microsoft.AspNetCore.Identity;

namespace MachineTest.Api.Auth;

public sealed class User : IdentityUser<Guid>
{
    public string TenantId { get; set; } = "demo-tenant";
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class Role : IdentityRole<Guid>
{
}

public sealed class UserClaim : IdentityUserClaim<Guid>
{
}

public sealed class UserRole : IdentityUserRole<Guid>
{
}

public sealed class UserLogin : IdentityUserLogin<Guid>
{
}

public sealed class RoleClaim : IdentityRoleClaim<Guid>
{
}

public sealed class UserToken : IdentityUserToken<Guid>
{
}

public sealed class UserPasskey : IdentityUserPasskey<Guid>
{
}
