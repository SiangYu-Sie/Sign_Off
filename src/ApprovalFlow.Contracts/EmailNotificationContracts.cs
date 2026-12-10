namespace ApprovalFlow.Contracts;

public sealed record EmailNotificationListResponse(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<EmailNotificationResponse> Items);

public sealed record EmailNotificationResponse(
    Guid Id,
    Guid? RequestId,
    string RecipientEmail,
    string TemplateKey,
    string Subject,
    string Status,
    int AttemptCount,
    DateTime NextAttemptAtUtc,
    DateTime CreatedAtUtc,
    DateTime? SentAtUtc,
    string? LastError,
    string RowVersion);
