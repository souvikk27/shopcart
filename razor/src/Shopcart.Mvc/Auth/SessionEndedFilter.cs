using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Shopcart.Mvc.Api;

namespace Shopcart.Mvc.Auth;

/// <summary>The API refused to refresh (signed out elsewhere, deactivated, role changed): drop the cookie and sign in again.</summary>
public sealed class SessionEndedFilter : IAsyncExceptionFilter
{
    public async Task OnExceptionAsync(ExceptionContext context)
    {
        if (context.Exception is not SessionEndedException) return;
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        context.Result = new RedirectResult("/login");
        context.ExceptionHandled = true;
    }
}
