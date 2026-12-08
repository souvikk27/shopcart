using System.Text.Json;

namespace Shopcart.Blazor.Api;

/// <summary>A failed API call. <see cref="Exception.Message"/> is one readable sentence, preferring the server's own words.</summary>
public sealed class ApiException(int status, JsonElement problem = default, int? retryAfterSeconds = null)
    : Exception(Describe(status, problem, retryAfterSeconds))
{
    /// <summary>HTTP status, or 0 when the API could not be reached.</summary>
    public int Status { get; } = status;

    public bool IsConflict => Status == 409;

    public string? ErrorCode => Property(problem, "errorCode")?.GetString();

    /// <summary>The current row the API sends with a concurrency conflict.</summary>
    public T? ServerValues<T>() =>
        Property(problem, "serverValues") is { ValueKind: JsonValueKind.Object } values ? values.Deserialize<T>(ApiClient.Json) : default;

    internal static string Describe(int status, JsonElement problem, int? retryAfterSeconds)
    {
        string? detail = Property(problem, "detail")?.GetString();
        if (status == 0) return "Cannot reach the API. Check that it is running.";
        if (status == 403) return detail ?? "You do not have permission to do that.";
        if (status == 429) return $"Too many requests. Try again in {retryAfterSeconds ?? 10} seconds.";

        JsonElement? errors = Property(problem, "errors");
        if (Property(problem, "errorCode")?.GetString() == "validation_failed" && errors is { ValueKind: JsonValueKind.Array } list && list.GetArrayLength() > 0)
        {
            return string.Join(" ", list.EnumerateArray()
                .Select(entry => entry.ValueKind == JsonValueKind.String ? entry.GetString() : Property(entry, "errorMessage")?.GetString())
                .Where(text => !string.IsNullOrEmpty(text)));
        }

        if (errors is { ValueKind: JsonValueKind.Object } byField)
        {
            return string.Join(" ", byField.EnumerateObject()
                .SelectMany(field => field.Value.ValueKind == JsonValueKind.Array ? field.Value.EnumerateArray() : Enumerable.Empty<JsonElement>())
                .Select(message => message.GetString()));
        }

        return detail ?? Property(problem, "title")?.GetString() ?? "Something went wrong.";
    }

    private static JsonElement? Property(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value) && value.ValueKind != JsonValueKind.Null
            ? value
            : null;
}
