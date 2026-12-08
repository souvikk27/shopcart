using Microsoft.AspNetCore.Components;

namespace Shopcart.Blazor.State;

/// <summary>List pages keep filters, sort and page in the URL, so a reload or a shared link shows the same view.</summary>
public static class QueryNavigation
{
    /// <summary>Sets one query value (null or "" removes it). Any change other than the page itself goes back to page 1.</summary>
    public static void SetQuery(this NavigationManager navigation, string key, object? value, bool replace = false)
    {
        Dictionary<string, object?> values = new() { ["page"] = 1, [key] = value is "" ? null : value };
        navigation.NavigateTo(navigation.GetUriWithQueryParameters(values), replace: replace);
    }

    public static void SetSort(this NavigationManager navigation, string column, string order, bool resetPage)
    {
        Dictionary<string, object?> values = new() { ["sort"] = column, ["order"] = order };
        if (resetPage) values["page"] = 1;
        navigation.NavigateTo(navigation.GetUriWithQueryParameters(values));
    }

    public static void ClearQuery(this NavigationManager navigation) =>
        navigation.NavigateTo(navigation.GetUriWithQueryParameters(new Dictionary<string, object?>
        {
            ["page"] = null, ["pageSize"] = null, ["sort"] = null, ["order"] = null, ["search"] = null,
            ["status"] = null, ["stock"] = null, ["role"] = null, ["activity"] = null
        }));

    public static string SortMark(string column, string sort, string order) => sort == column ? (order == "asc" ? " ↑" : " ↓") : "";
}
