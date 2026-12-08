using FluentValidation;
using MachineTest.Api.Auth;

namespace MachineTest.Api.Features.Users;

public enum UserStatusFilter
{
    Active = 1,
    Inactive = 2
}

public enum OrderActivityFilter
{
    HasOrders = 1,
    HasPending = 2,
    NoOrders = 3
}

public sealed record UserListRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Role = null,
    UserStatusFilter? Status = null,
    OrderActivityFilter? Activity = null,
    string Sort = "name",
    string Direction = "asc")
{
    public int SafePage => Math.Max(Page, 1);
    public int SafePageSize => Math.Clamp(PageSize, 1, 100);
}

public sealed record CreateUserRequest(string UserName, string Email, string Password, string Role);
public sealed record UpdateUserRequest(string Email, string Role, bool IsActive);

/// <summary>Order figures are aggregated by joining Users to Orders: spend counts approved orders only.</summary>
public sealed record UserDto(
    Guid Id,
    string UserName,
    string? Email,
    IReadOnlyList<string> Roles,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    int OrderCount,
    int PendingOrderCount,
    decimal TotalSpent,
    DateTimeOffset? LastOrderAtUtc);

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(request => request.UserName).NotEmpty().MaximumLength(64).Matches("^[A-Za-z0-9._-]+$")
            .WithMessage("User name may contain only letters, digits, '.', '_' and '-'.");
        RuleFor(request => request.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(request => request.Password).NotEmpty().MinimumLength(8);
        RuleFor(request => request.Role).Must(role => AppRoles.All.Contains(role)).WithMessage("Role must be Admin or Customer.");
    }
}

public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(request => request.Role).Must(role => AppRoles.All.Contains(role)).WithMessage("Role must be Admin or Customer.");
    }
}
