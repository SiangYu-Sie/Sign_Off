using System.Text.Json;
using ApprovalFlow.Domain.Entities;

namespace ApprovalFlow.UnitTests.Domain;

public sealed class AuditLogTests
{
    [Fact]
    public void Constructor_NormalizesValuesAndPreservesValidJson()
    {
        var actorId = Guid.NewGuid();
        var occurredAt = new DateTime(2026, 7, 25, 8, 0, 0);

        var log = new AuditLog(
            actorId,
            " UserProfile.StatusChanged ",
            " UserProfile ",
            " user-123 ",
            """{ "previousIsActive": true, "currentIsActive": false }""",
            " 127.0.0.1 ",
            occurredAt);

        Assert.Equal(actorId, log.ActorId);
        Assert.Equal("UserProfile.StatusChanged", log.EventType);
        Assert.Equal("UserProfile", log.EntityType);
        Assert.Equal("user-123", log.EntityId);
        Assert.Equal("127.0.0.1", log.IpAddress);
        Assert.Equal(DateTimeKind.Utc, log.CreatedAtUtc.Kind);
        using var payload = JsonDocument.Parse(log.PayloadJson);
        Assert.False(payload.RootElement.GetProperty("currentIsActive").GetBoolean());
    }

    [Fact]
    public void Constructor_UsesEmptyObjectWhenPayloadIsMissing()
    {
        var log = new AuditLog(
            null,
            "System.Event",
            "System",
            "approval-flow",
            null,
            null,
            DateTime.UtcNow);

        Assert.Equal("{}", log.PayloadJson);
        Assert.Null(log.ActorId);
        Assert.Null(log.IpAddress);
    }

    [Fact]
    public void Constructor_RejectsInvalidJson()
    {
        Assert.ThrowsAny<JsonException>(() => new AuditLog(
            null,
            "System.Event",
            "System",
            "approval-flow",
            "{not-json}",
            null,
            DateTime.UtcNow));
    }

    [Fact]
    public void Constructor_RejectsOversizedEventType()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AuditLog(
            null,
            new string('x', 101),
            "System",
            "approval-flow",
            "{}",
            null,
            DateTime.UtcNow));
    }
}
