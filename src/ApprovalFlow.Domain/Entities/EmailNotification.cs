using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Domain.Entities;

public sealed class EmailNotification
{
    private EmailNotification() { }

    public EmailNotification(
        Guid? requestId,
        Guid? recipientUserId,
        string recipientEmail,
        string templateKey,
        string subject,
        string bodyHtml,
        DateTime createdAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipientEmail);
        ArgumentException.ThrowIfNullOrWhiteSpace(templateKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(bodyHtml);

        Id = Guid.NewGuid();
        RequestId = requestId;
        RecipientUserId = recipientUserId;
        RecipientEmail = recipientEmail.Trim();
        TemplateKey = templateKey.Trim();
        Subject = subject.Trim();
        BodyHtml = bodyHtml;
        Status = EmailNotificationStatus.Pending;
        CreatedAtUtc = AsUtc(createdAtUtc);
        NextAttemptAtUtc = CreatedAtUtc;
    }

    public Guid Id { get; private set; }
    public Guid? RequestId { get; private set; }
    public FormRequest? Request { get; private set; }
    public Guid? RecipientUserId { get; private set; }
    public UserProfile? RecipientUser { get; private set; }
    public string RecipientEmail { get; private set; } = string.Empty;
    public string TemplateKey { get; private set; } = string.Empty;
    public string Subject { get; private set; } = string.Empty;
    public string BodyHtml { get; private set; } = string.Empty;
    public EmailNotificationStatus Status { get; private set; }
    public int AttemptCount { get; private set; }
    public DateTime NextAttemptAtUtc { get; private set; }
    public DateTime? LockedUntilUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? SentAtUtc { get; private set; }
    public string? LastError { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public Guid? ApprovalTaskId { get; private set; }
    public long? ReminderSequence { get; private set; }

    public void LinkApprovalReminder(Guid taskId, long sequence)
    {
        if (taskId == Guid.Empty || sequence < 0 || ApprovalTaskId is not null
            || TemplateKey is not ("ApprovalOverdue" or "ApprovalEscalated") || RecipientUserId is null)
            throw new DomainException("Invalid approval reminder identity.");
        ApprovalTaskId = taskId;
        ReminderSequence = sequence;
    }

    public void Claim(DateTime occurredAtUtc, TimeSpan lease)
    {
        var now = AsUtc(occurredAtUtc);
        var canClaim =
            (Status == EmailNotificationStatus.Pending
                && NextAttemptAtUtc <= now)
            || (Status == EmailNotificationStatus.Processing
                && LockedUntilUtc <= now);
        if (!canClaim)
        {
            throw new DomainException("Email notification is not ready to be claimed.");
        }

        Status = EmailNotificationStatus.Processing;
        AttemptCount++;
        LockedUntilUtc = now.Add(lease);
    }

    public void MarkSent(DateTime occurredAtUtc)
    {
        EnsureProcessing();
        Status = EmailNotificationStatus.Sent;
        SentAtUtc = AsUtc(occurredAtUtc);
        LockedUntilUtc = null;
        LastError = null;
    }

    public void MarkFailed(
        string error,
        DateTime occurredAtUtc,
        int maxAttempts,
        TimeSpan retryDelay)
    {
        EnsureProcessing();
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        var now = AsUtc(occurredAtUtc);
        LastError = error.Trim().Length > 2000
            ? error.Trim()[..2000]
            : error.Trim();
        LockedUntilUtc = null;
        if (AttemptCount >= maxAttempts)
        {
            Status = EmailNotificationStatus.Failed;
            NextAttemptAtUtc = now;
            return;
        }

        Status = EmailNotificationStatus.Pending;
        NextAttemptAtUtc = now.Add(retryDelay);
    }

    public void Retry(DateTime occurredAtUtc)
    {
        if (Status is not (EmailNotificationStatus.Failed
            or EmailNotificationStatus.Pending))
        {
            throw new DomainException("Only failed or pending notifications can be retried.");
        }

        Status = EmailNotificationStatus.Pending;
        AttemptCount = 0;
        NextAttemptAtUtc = AsUtc(occurredAtUtc);
        LockedUntilUtc = null;
        LastError = null;
        SentAtUtc = null;
    }

    public void CancelUnsent()
    {
        if (Status == EmailNotificationStatus.Sent) return;
        Status = EmailNotificationStatus.Cancelled;
        LockedUntilUtc = null;
    }

    private void EnsureProcessing()
    {
        if (Status != EmailNotificationStatus.Processing)
        {
            throw new DomainException("Email notification is not being processed.");
        }
    }

    private static DateTime AsUtc(DateTime value) =>
        DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
