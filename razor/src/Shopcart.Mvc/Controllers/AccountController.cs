using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shopcart.Mvc.Api;
using Shopcart.Mvc.Auth;
using Shopcart.Mvc.Infrastructure;
using Shopcart.Mvc.Models;

namespace Shopcart.Mvc.Controllers;

[AllowAnonymous]
public sealed class AccountController(SessionStore sessions, CartStore carts) : Controller
{
    [HttpGet("/login")]
    public IActionResult Login() => User.Identity?.IsAuthenticated == true ? Redirect("/") : View(new LoginForm());

    [HttpPost("/login")]
    public async Task<IActionResult> Login(LoginForm form, string? returnUrl)
    {
        if (!ModelState.IsValid) return View(form);
        return await SignInAsync("/api/v1/auth/login", new { form.UserName, form.Password }, returnUrl) ?? View(form);
    }

    [HttpGet("/register")]
    public IActionResult Register() => View(new RegisterForm());

    [HttpPost("/register")]
    public async Task<IActionResult> Register(RegisterForm form)
    {
        if (!ModelState.IsValid) return View(form);
        return await SignInAsync("/api/v1/auth/register", new { form.UserName, form.Email, form.Password, form.TenantId }, null) ?? View(form);
    }

    [HttpPost("/logout")]
    public async Task<IActionResult> Logout()
    {
        string? sessionId = SessionStore.SessionId(User);
        carts.Clear(sessionId);
        await sessions.SignOutAsync(sessionId);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Redirect("/login");
    }

    private async Task<IActionResult?> SignInAsync(string path, object body, string? returnUrl)
    {
        try
        {
            ClaimsPrincipal principal = await sessions.SignInAsync(path, body);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, new AuthenticationProperties { IsPersistent = true });
            return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
        }
        catch (ApiException exception)
        {
            ViewData["Error"] = exception.Message;
            return null;
        }
    }
}
