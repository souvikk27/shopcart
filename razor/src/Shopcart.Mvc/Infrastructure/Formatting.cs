using System.Globalization;

namespace Shopcart.Mvc.Infrastructure;

/// <summary>Formats dates in the browser's time zone, which the layout reports in the "tz" cookie.</summary>
public sealed class ClientTime(IHttpContextAccessor httpContextAccessor)
{
    private TimeZoneInfo? zone;

    private TimeZoneInfo Zone => zone ??=
        httpContextAccessor.HttpContext?.Request.Cookies["tz"] is string id && TimeZoneInfo.TryFindSystemTimeZoneById(id, out TimeZoneInfo? found)
            ? found
            : TimeZoneInfo.Utc;

    /// <summary>Like the React UI's Intl "medium" date and "short" time: Dec 8, 2026, 7:45 AM.</summary>
    public string Format(DateTimeOffset? value) =>
        value is null ? "—" : TimeZoneInfo.ConvertTime(value.Value, Zone).ToString("MMM d, yyyy, h:mm tt", CultureInfo.InvariantCulture);
}

public static class Money
{
    private static readonly CultureInfo UnitedStates = CultureInfo.GetCultureInfo("en-US");

    public static string Format(decimal value) => value.ToString("C", UnitedStates);
}
