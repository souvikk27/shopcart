using MachineTest.Api.Domain;

namespace MachineTest.Api.Reliability;

public sealed class IdempotencyRecord : BaseEntity
{
    public string Key { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string Route { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string ResponseBody { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; set; }
}
