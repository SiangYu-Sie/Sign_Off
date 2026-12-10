namespace ApprovalFlow.Contracts;

public sealed record AuditLogListResponse(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<AuditLogResponse> Items);

public sealed record AuditLogResponse(
    Guid Id,
    Guid? ActorId,
    string? ActorDisplayName,
    string EventType,
    string EntityType,
    string EntityId,
    string PayloadJson,
    string? IpAddress,
    DateTime CreatedAtUtc);
