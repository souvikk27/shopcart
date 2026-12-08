using System.Globalization;

namespace Shopcart.Mvc.Infrastructure;

/// <summary>List pages keep filters, sort and page in the URL, so a reload or a shared link shows the same view.</summary>
public static class QueryLinks
{
    /// <summary>
    /// The current URL with some query values changed (null or "" removes one). Any change other than the page
    /// itself goes back to page 1, and one-off view flags (edit, new, reject) are always dropped.
    /// </summary>
    public static string With(this HttpRequest request, params (string Key, object? Value)[] changes)
    {
        Dictionary<string, string> values = request.Query
            .Where(pair => pair.Key is not ("edit" or "new" or "reject"))
            .ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.OrdinalIgnoreCase);
        if (changes.All(change => change.Key != "page")) values.Remove("page");
        foreach ((string key, object? value) in changes)
        {
            string? text = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(text)) values.Remove(key);
            else values[key] = text;
        }

        return request.Path + QueryString.Create(values.Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value)));
    }

    public static string SortMark(string column, string sort, string order) => sort == column ? (order == "asc" ? " ↑" : " ↓") : "";
}

public static class QueryValues
{
    public static string? Text(this IQueryCollection query, string key) => query[key].ToString() is { Length: > 0 } value ? value : null;

    public static int Int(this IQueryCollection query, string key, int fallback) =>
        int.TryParse(query[key], NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) && value >= 1 ? value : fallback;

    /// <summary>The value when it is one of the allowed ones, else null.</summary>
    public static string? OneOf(this IQueryCollection query, string key, params string[] allowed) =>
        allowed.FirstOrDefault(value => value == query[key].ToString());
}

public static class SortLinks
{
    /// <summary>A sortable column header. Clicking the current column flips the order; another column starts at <paramref name="firstOrder"/>.</summary>
    public static Microsoft.AspNetCore.Html.IHtmlContent Header(HttpRequest request, string column, string label, string sort, string order, string firstOrder)
    {
        string next = sort == column ? (order == "asc" ? "desc" : "asc") : firstOrder;
        string href = System.Net.WebUtility.HtmlEncode(request.With(("sort", column), ("order", next)));
        string text = System.Net.WebUtility.HtmlEncode(label + QueryLinks.SortMark(column, sort, order));
        return new Microsoft.AspNetCore.Html.HtmlString($"""<a class="sort-link" href="{href}">{text}</a>""");
    }
}
