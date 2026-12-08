using MachineTest.Api.Auth;
using MachineTest.Api.Common;
using MachineTest.Api.Data;
using MachineTest.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MachineTest.Api.Features.Users;

public sealed class UserService(AppDbContext dbContext, UserManager<User> userManager, ICurrentUserService currentUser, TimeProvider timeProvider)
{
    public async Task<PagedResult<UserDto>> ListAsync(UserListRequest request, CancellationToken cancellationToken)
    {
        IQueryable<User> query = dbContext.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            string term = request.Search.Trim();
            query = query.Where(user => user.UserName!.Contains(term) || user.Email!.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            string role = request.Role.Trim().ToUpperInvariant();
            query = query.Where(user => dbContext.UserRoles.Any(link => link.UserId == user.Id
                && dbContext.Roles.Any(entity => entity.Id == link.RoleId && entity.NormalizedName == role)));
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        if (request.Status is UserStatusFilter status)
        {
            bool active = status == UserStatusFilter.Active;
            query = query.Where(user => (user.LockoutEnd == null || user.LockoutEnd <= now) == active);
        }

        query = request.Activity switch
        {
            OrderActivityFilter.HasOrders => query.Where(user => dbContext.Orders.Any(order => order.CustomerId == user.Id)),
            OrderActivityFilter.HasPending => query.Where(user => dbContext.Orders.Any(order => order.CustomerId == user.Id && order.Status == OrderStatus.Pending)),
            OrderActivityFilter.NoOrders => query.Where(user => !dbContext.Orders.Any(order => order.CustomerId == user.Id)),
            _ => query
        };

        // Order-based sorts use the same correlated subqueries as the projection, so SQL Server sorts before paging.
        bool ascending = request.Direction.Equals("asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<User> ordered = request.Sort.ToLowerInvariant() switch
        {
            "email" => ascending ? query.OrderBy(user => user.Email) : query.OrderByDescending(user => user.Email),
            "created" => ascending ? query.OrderBy(user => user.CreatedAtUtc) : query.OrderByDescending(user => user.CreatedAtUtc),
            "orders" => ascending
                ? query.OrderBy(user => dbContext.Orders.Count(order => order.CustomerId == user.Id))
                : query.OrderByDescending(user => dbContext.Orders.Count(order => order.CustomerId == user.Id)),
            "spent" => ascending
                ? query.OrderBy(user => dbContext.Orders.Where(order => order.CustomerId == user.Id && order.Status == OrderStatus.Approved).Sum(order => (decimal?)order.TotalAmount) ?? 0)
                : query.OrderByDescending(user => dbContext.Orders.Where(order => order.CustomerId == user.Id && order.Status == OrderStatus.Approved).Sum(order => (decimal?)order.TotalAmount) ?? 0),
            "lastorder" => ascending
                ? query.OrderBy(user => dbContext.Orders.Where(order => order.CustomerId == user.Id).Max(order => (DateTimeOffset?)order.CreatedAtUtc))
                : query.OrderByDescending(user => dbContext.Orders.Where(order => order.CustomerId == user.Id).Max(order => (DateTimeOffset?)order.CreatedAtUtc)),
            _ => ascending ? query.OrderBy(user => user.UserName) : query.OrderByDescending(user => user.UserName)
        };

        int total = await query.CountAsync(cancellationToken);
        List<UserDto> items = await Project(ordered.ThenBy(user => user.Id)
                .Skip((request.SafePage - 1) * request.SafePageSize)
                .Take(request.SafePageSize))
            .ToListAsync(cancellationToken);
        return new PagedResult<UserDto>(items, request.SafePage, request.SafePageSize, total, null);
    }

    public Task<UserDto?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        return Project(dbContext.Users.AsNoTracking().Where(user => user.Id == id)).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<Result<UserDto>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        User user = new()
        {
            Id = Guid.NewGuid(),
            UserName = request.UserName.Trim(),
            Email = request.Email.Trim(),
            EmailConfirmed = true,
            TenantId = currentUser.TenantId ?? "demo-tenant",
            CreatedAtUtc = timeProvider.GetUtcNow()
        };

        IdentityResult created = await userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            return Result.Failure<UserDto>([.. created.Errors.Select(ToError)]);
        }

        IdentityResult roleAdded = await userManager.AddToRoleAsync(user, request.Role);
        if (!roleAdded.Succeeded)
        {
            await userManager.DeleteAsync(user);
            return Result.Failure<UserDto>([.. roleAdded.Errors.Select(ToError)]);
        }

        return Result.Success((await GetAsync(user.Id, cancellationToken))!);
    }

    public async Task<Result<UserDto>> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        User? user = await userManager.FindByIdAsync(id.ToString("D"));
        if (user is null)
        {
            return Result.Failure<UserDto>(Errors.NotFound("User"));
        }

        IList<string> roles = await userManager.GetRolesAsync(user);
        bool isAdmin = roles.Contains(AppRoles.Admin);
        bool losesAdmin = isAdmin && (request.Role != AppRoles.Admin || !request.IsActive);
        if (losesAdmin && IsSelf(id))
        {
            return Result.Failure<UserDto>(Errors.InvalidState("You cannot remove your own admin access or deactivate yourself."));
        }

        if (losesAdmin && await ActiveAdminCountAsync(cancellationToken) <= 1)
        {
            return Result.Failure<UserDto>(Errors.InvalidState("At least one active admin must remain."));
        }

        if (!string.Equals(user.Email, request.Email.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            IdentityResult emailSet = await userManager.SetEmailAsync(user, request.Email.Trim());
            if (!emailSet.Succeeded)
            {
                return Result.Failure<UserDto>([.. emailSet.Errors.Select(ToError)]);
            }
        }

        if (!roles.SequenceEqual([request.Role]))
        {
            await userManager.RemoveFromRolesAsync(user, roles);
            await userManager.AddToRoleAsync(user, request.Role);
        }

        bool currentlyActive = user.LockoutEnd is null || user.LockoutEnd <= timeProvider.GetUtcNow();
        if (currentlyActive != request.IsActive)
        {
            await userManager.SetLockoutEnabledAsync(user, true);
            await userManager.SetLockoutEndDateAsync(user, request.IsActive ? null : DateTimeOffset.MaxValue);
        }

        bool sessionsInvalid = !request.IsActive || !roles.SequenceEqual([request.Role]);
        if (sessionsInvalid)
        {
            // Roles live in the access token, so revoke refresh tokens: the user picks up the change
            // (or is locked out) within one access-token lifetime instead of after 30 days.
            await RevokeSessionsAsync(id, cancellationToken);
        }

        return Result.Success((await GetAsync(id, cancellationToken))!);
    }

    /// <summary>Hard-deletes users with no order history. Users who have orders must be deactivated instead.</summary>
    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (IsSelf(id))
        {
            return Result.Failure<bool>(Errors.InvalidState("You cannot delete your own account."));
        }

        User? user = await userManager.FindByIdAsync(id.ToString("D"));
        if (user is null)
        {
            return Result.Failure<bool>(Errors.NotFound("User"));
        }

        bool hasHistory = await dbContext.Orders.IgnoreQueryFilters().AnyAsync(order => order.CustomerId == id || order.DecidedById == id, cancellationToken);
        if (hasHistory)
        {
            return Result.Failure<bool>(Errors.InvalidState("This user has order history. Deactivate the account instead of deleting it."));
        }

        if (await userManager.IsInRoleAsync(user, AppRoles.Admin) && await ActiveAdminCountAsync(cancellationToken) <= 1)
        {
            return Result.Failure<bool>(Errors.InvalidState("At least one active admin must remain."));
        }

        await RevokeSessionsAsync(id, cancellationToken);
        IdentityResult deleted = await userManager.DeleteAsync(user);
        return deleted.Succeeded ? Result.Success(true) : Result.Failure<bool>([.. deleted.Errors.Select(ToError)]);
    }

    private IQueryable<UserDto> Project(IQueryable<User> query)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        // Users -> UserRoles -> Roles for role names, and Users -> Orders for the order aggregates,
        // translated by EF into one SQL statement with correlated subqueries.
        return query.Select(user => new UserDto(
            user.Id,
            user.UserName ?? string.Empty,
            user.Email,
            dbContext.UserRoles
                .Where(link => link.UserId == user.Id)
                .Join(dbContext.Roles, link => link.RoleId, role => role.Id, (link, role) => role.Name!)
                .ToList(),
            user.LockoutEnd == null || user.LockoutEnd <= now,
            user.CreatedAtUtc,
            dbContext.Orders.Count(order => order.CustomerId == user.Id),
            dbContext.Orders.Count(order => order.CustomerId == user.Id && order.Status == OrderStatus.Pending),
            dbContext.Orders.Where(order => order.CustomerId == user.Id && order.Status == OrderStatus.Approved).Sum(order => (decimal?)order.TotalAmount) ?? 0,
            dbContext.Orders.Where(order => order.CustomerId == user.Id).Max(order => (DateTimeOffset?)order.CreatedAtUtc)));
    }

    private Task<int> ActiveAdminCountAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        string adminRole = AppRoles.Admin.ToUpperInvariant();
        return dbContext.Users.CountAsync(user =>
            (user.LockoutEnd == null || user.LockoutEnd <= now)
            && dbContext.UserRoles.Any(link => link.UserId == user.Id
                && dbContext.Roles.Any(role => role.Id == link.RoleId && role.NormalizedName == adminRole)), cancellationToken);
    }

    private Task<int> RevokeSessionsAsync(Guid userId, CancellationToken cancellationToken)
    {
        string id = userId.ToString("D");
        DateTimeOffset now = timeProvider.GetUtcNow();
        return dbContext.RefreshTokens
            .Where(token => token.UserId == id && token.RevokedAtUtc == null)
            .ExecuteUpdateAsync(update => update.SetProperty(token => token.RevokedAtUtc, now), cancellationToken);
    }

    private bool IsSelf(Guid id) => string.Equals(currentUser.UserId, id.ToString("D"), StringComparison.OrdinalIgnoreCase);

    private static ResultError ToError(IdentityError error) =>
        error.Code.StartsWith("Duplicate", StringComparison.Ordinal) ? Errors.Duplicate(error.Description) : Errors.Validation(error.Description);
}
