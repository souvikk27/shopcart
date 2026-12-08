using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shopcart.Mvc.Api;
using Shopcart.Mvc.Auth;
using Shopcart.Mvc.Infrastructure;
using Shopcart.Mvc.Models;

namespace Shopcart.Mvc.Controllers;

[Authorize]
public abstract class AppController(ApiClient api) : Controller
{
    protected ApiClient Api => api;
    protected string SessionId => SessionStore.SessionId(User)!;
    protected Guid UserId => Guid.TryParse(User.FindFirst("sub")?.Value, out Guid id) ? id : Guid.Empty;
    protected bool IsAdmin => User.IsInRole("Admin");

    protected IActionResult Back(string? returnUrl, string fallback) => LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : fallback);

    /// <summary>Loads one page of a list endpoint; a failure becomes the list's error state instead of an exception.</summary>
    protected async Task<ListState<T>> LoadListAsync<T>(string path, string defaultSort, string defaultOrder, params (string Key, object? Value)[] filters)
    {
        IQueryCollection query = Request.Query;
        int page = query.Int("page", 1);
        int pageSize = query.Int("pageSize", 20);
        string sort = query.Text("sort") ?? defaultSort;
        string order = query.OneOf("order", "asc", "desc") ?? defaultOrder;
        string search = query.Text("search") ?? "";
        try
        {
            PagedResult<T> result = await Api.GetAsync<PagedResult<T>>(path + "?" + ApiClient.Query(
                [("page", page), ("pageSize", pageSize), ("sort", sort), ("direction", order), ("search", search.Trim()), .. filters]));
            return new ListState<T>(result.Items, result.TotalCount ?? 0, page, pageSize, sort, order, search, null);
        }
        catch (ApiException exception)
        {
            return new ListState<T>([], 0, page, pageSize, sort, order, search, exception.Message);
        }
    }

    /// <summary>A URL like ?page=9 can outlive its data (filters changed, rows deleted): the last real page instead.</summary>
    protected string? PastLastPage<T>(ListState<T> list)
    {
        int last = Paging.TotalPages(list.Total, list.PageSize);
        return last > 0 && list.Page > last ? Request.With(("page", last)) : null;
    }
}
