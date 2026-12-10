using System.Text.Json;

namespace ApprovalFlow.Domain.Entities;

public sealed class AuditLog
{
    private AuditLog() { }

    public AuditLog(
        Guid? actorId,
        string eventType,
        string entityType,
        string entityId,
        string? payloadJson,
        string? ipAddress,
        DateTime createdAtUtc)
    {
        Id = Guid.NewGuid();
        ActorId = actorId;
        EventType = Require(eventType, nameof(eventType), 100);
        EntityType = Require(entityType, nameof(entityType), 100);
        EntityId = Require(entityId, nameof(entityId), 100);
        PayloadJson = NormalizeJson(payloadJson);
        IpAddress = NormalizeOptional(ipAddress, nameof(ipAddress), 45);
        CreatedAtUtc = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
    }

    public Guid Id { get; private set; }
    public Guid? ActorId { get; private set; }
    public string EventType { get; private set; } = string.Empty;
    public string EntityType { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
    public string? IpAddress { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private static string Require(string value, string name, int maxLength)
    {
        var normalized = value?.Trim();
        ArgumentException.ThrowIfNullOrEmpty(normalized, name);
        return normalized.Length <= maxLength
            ? normalized
            : throw new ArgumentOutOfRangeException(
                name,
                $"Maximum length is {maxLength}.");
    }

    private static string NormalizeJson(string? value)
    {
        var normalized = string.IsNullOrWhiteSpace(value) ? "{}" : value;
        using var document = JsonDocument.Parse(normalized);
        return JsonSerializer.Serialize(document.RootElement);
    }

    private static string? NormalizeOptional(
        string? value,
        string name,
        int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim();
        return normalized.Length <= maxLength
            ? normalized
            : throw new ArgumentOutOfRangeException(
                name,
                $"Maximum length is {maxLength}.");
    }
}
