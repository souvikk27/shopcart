using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shopcart.Mvc.Api;
using Shopcart.Mvc.Infrastructure;
using Shopcart.Mvc.Models;

namespace Shopcart.Mvc.Controllers;

[Authorize(Roles = "Admin")]
public sealed class UsersController(ApiClient api) : AppController(api)
{
    /// <summary>The list; "?new=true" or "?edit={id}" also opens the user dialog over it.</summary>
    [HttpGet("/users")]
    public async Task<IActionResult> Index(Guid? edit, bool @new)
    {
        UserEditForm? editing = null;
        string? error = null;
        if (edit is Guid id)
        {
            try
            {
                UserDto user = await Api.GetAsync<UserDto>($"/api/v1/users/{id}");
                editing = new UserEditForm
                {
                    Id = user.Id, UserName = user.UserName, Email = user.Email ?? "",
                    Role = user.Roles.Contains("Admin") ? "Admin" : "Customer", IsActive = user.IsActive
                };
            }
            catch (ApiException exception)
            {
                error = exception.Message;
            }
        }

        return await RenderAsync(@new ? new UserCreateForm() : null, editing, null, error);
    }

    /// <summary>
    /// Both dialogs post to the list's own URL, so a validation error re-renders the same view with the dialog open.
    /// Only the submitted dialog's fields are validated.
    /// </summary>
    [HttpPost("/users")]
    public async Task<IActionResult> Save(string command, [Bind(Prefix = "Creating")] UserCreateForm creating, [Bind(Prefix = "Editing")] UserEditForm editing)
    {
        bool create = command == "create";
        ModelState.Clear();
        if (!(create ? TryValidateModel(creating, "Creating") : TryValidateModel(editing, "Editing")))
            return await RenderAsync(create ? creating : null, create ? null : editing, null, null);
        try
        {
            if (create)
                await Api.SendAsync<UserDto>(HttpMethod.Post, "/api/v1/users", new CreateUserRequest(creating.UserName, creating.Email, creating.Password, creating.Role));
            else
                await Api.SendAsync<UserDto>(HttpMethod.Put, $"/api/v1/users/{editing.Id}", new UpdateUserRequest(editing.Email, editing.Role, editing.IsActive));
            return Redirect(Request.With());
        }
        catch (ApiException exception)
        {
            return await RenderAsync(create ? creating : null, create ? null : editing, exception.Message, null);
        }
    }

    [HttpPost("/users/{id:guid}/delete")]
    public async Task<IActionResult> Delete(Guid id, string? returnUrl)
    {
        try
        {
            await Api.SendAsync(HttpMethod.Delete, $"/api/v1/users/{id}");
        }
        catch (ApiException exception)
        {
            TempData["RemoveError"] = exception.Message;
        }

        return Back(returnUrl, "/users");
    }

    private async Task<IActionResult> RenderAsync(UserCreateForm? creating, UserEditForm? editing, string? editorError, string? removeError)
    {
        string? role = Request.Query.OneOf("role", "Admin", "Customer");
        string? status = Request.Query.OneOf("status", "Active", "Inactive");
        string? activity = Request.Query.OneOf("activity", "HasOrders", "HasPending", "NoOrders");
        ListState<UserDto> list = await LoadListAsync<UserDto>("/api/v1/users", "name", "asc", ("role", role), ("status", status), ("activity", activity));
        if (creating is null && editing is null && PastLastPage(list) is string last) return Redirect(last);
        return View("Index", new UsersPage
        {
            List = list,
            Role = role,
            Status = status,
            Activity = activity,
            MyId = UserId,
            RemoveError = removeError ?? TempData["RemoveError"] as string,
            Creating = creating,
            Editing = editing,
            EditorError = editorError
        });
    }
}
