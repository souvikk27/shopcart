namespace MachineTest.Api.Domain;

public sealed class AuditLog : BaseEntity
{
    public string EntityName { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? UserId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
    public string ChangesJson { get; set; } = "{}";
}
