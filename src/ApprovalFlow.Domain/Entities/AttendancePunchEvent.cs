using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Domain.Entities;

public sealed class AttendancePunchEvent
{
    private AttendancePunchEvent() { }

    public AttendancePunchEvent(
        Guid userId,
        AttendancePunchType type,
        string idempotencyKey,
        string source,
        DateTime occurredAtUtc)
    {
        if (userId == Guid.Empty) throw new ArgumentException("User id is required.", nameof(userId));
        if (!Enum.IsDefined(type)) throw new ArgumentOutOfRangeException(nameof(type));
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Trim().Length > 100)
            throw new ArgumentException("A non-empty idempotency key of at most 100 characters is required.", nameof(idempotencyKey));
        if (string.IsNullOrWhiteSpace(source) || source.Trim().Length > 30)
            throw new ArgumentException("A non-empty source of at most 30 characters is required.", nameof(source));

        Id = Guid.NewGuid();
        UserId = userId;
        Type = type;
        IdempotencyKey = idempotencyKey.Trim();
        Source = source.Trim();
        OccurredAtUtc = DateTime.SpecifyKind(occurredAtUtc, DateTimeKind.Utc);
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public UserProfile User { get; private set; } = null!;
    public AttendancePunchType Type { get; private set; }
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string Source { get; private set; } = string.Empty;
    public DateTime OccurredAtUtc { get; private set; }
}
