using Asp.Versioning;
using MachineTest.Api.Auth;
using MachineTest.Api.Common;
using MachineTest.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MachineTest.Api.Features.Users;

/// <summary>User administration. Admin only.</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/users")]
[Authorize(Roles = AppRoles.Admin)]
public sealed class UsersController(UserService userService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<UserDto>>> List([FromQuery] UserListRequest request, CancellationToken cancellationToken)
    {
        return Ok(await userService.ListAsync(request, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<UserDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        UserDto? user = await userService.GetAsync(id, cancellationToken);
        return user is null ? this.ToProblem([Errors.NotFound("User")]) : Ok(user);
    }

    [HttpPost]
    [EnableRateLimiting("Api")]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        Result<UserDto> result = await userService.CreateAsync(request, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id, version = "1" }, result.Value)
            : this.ToProblem(result.Errors);
    }

    /// <summary>Changes email, role and active state. Deactivating or changing a role revokes the user's refresh tokens.</summary>
    [HttpPut("{id:guid}")]
    [EnableRateLimiting("Api")]
    public async Task<ActionResult<UserDto>> Update(Guid id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        Result<UserDto> result = await userService.UpdateAsync(id, request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Errors);
    }

    [HttpDelete("{id:guid}")]
    [EnableRateLimiting("Api")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        Result<bool> result = await userService.DeleteAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Errors);
    }
}
