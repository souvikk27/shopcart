using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shopcart.Mvc.Api;

namespace Shopcart.Mvc.Controllers;

[Authorize(Roles = "Admin")]
public sealed class DashboardController(ApiClient api) : AppController(api)
{
    [HttpGet("/dashboard")]
    public async Task<IActionResult> Index()
    {
        try
        {
            return View(await Api.GetAsync<DashboardDto>("/api/v1/dashboard"));
        }
        catch (ApiException exception)
        {
            ViewData["Error"] = exception.Message;
            return View((DashboardDto?)null);
        }
    }
}
