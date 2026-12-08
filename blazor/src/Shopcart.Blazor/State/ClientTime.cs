using System.Globalization;

namespace Shopcart.Blazor.State;

/// <summary>Formats dates in the browser's time zone, which the page reports in the "tz" cookie (see App.razor).</summary>
public sealed class ClientTime
{
    private TimeZoneInfo zone = TimeZoneInfo.Utc;

    public void Use(string? timeZoneId)
    {
        if (timeZoneId is not null && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out TimeZoneInfo? found)) zone = found;
    }

    /// <summary>Same shape as the React UI's Intl "medium" date and "short" time: Dec 8, 2026, 7:45 AM.</summary>
    public string Format(DateTimeOffset? value) =>
        value is null ? "—" : TimeZoneInfo.ConvertTime(value.Value, zone).ToString("MMM d, yyyy, h:mm tt", CultureInfo.InvariantCulture);
}

public static class Money
{
    private static readonly CultureInfo UnitedStates = CultureInfo.GetCultureInfo("en-US");

    public static string Format(decimal value) => value.ToString("C", UnitedStates);
}
