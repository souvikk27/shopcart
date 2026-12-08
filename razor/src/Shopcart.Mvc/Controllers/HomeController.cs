using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Shopcart.Mvc.Controllers;

[Authorize]
public sealed class HomeController : Controller
{
    /// <summary>The landing page for a role; unknown paths end up here too.</summary>
    [HttpGet("/")]
    [HttpGet("/{*path}", Order = int.MaxValue)]
    public IActionResult Index() => Redirect(User.IsInRole("Admin") ? "/dashboard" : "/shop");
}
