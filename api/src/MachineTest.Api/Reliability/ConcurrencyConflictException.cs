namespace MachineTest.Api.Reliability;

/// <summary>Thrown when an If-Match/row-version check fails; carries the current server state for the 409 body.</summary>
public sealed class ConcurrencyConflictException(object? currentValue) : Exception("The resource was changed by another request.")
{
    public object? CurrentValue { get; } = currentValue;
}
