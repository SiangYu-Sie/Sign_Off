using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.UnitTests.Domain;

public sealed class EmailNotificationTests
{
    [Fact]
    public void ClaimAndSend_RecordsAttemptAndCompletion()
    {
        var now = new DateTime(2026, 7, 25, 1, 0, 0, DateTimeKind.Utc);
        var notification = Create(now);

        notification.Claim(now, TimeSpan.FromMinutes(5));
        notification.MarkSent(now.AddSeconds(2));

        Assert.Equal(EmailNotificationStatus.Sent, notification.Status);
        Assert.Equal(1, notification.AttemptCount);
        Assert.Equal(now.AddSeconds(2), notification.SentAtUtc);
        Assert.Null(notification.LockedUntilUtc);
    }

    [Fact]
    public void FailedAttempt_IsScheduledWithDelayBeforeMaximum()
    {
        var now = new DateTime(2026, 7, 25, 1, 0, 0, DateTimeKind.Utc);
        var notification = Create(now);
        notification.Claim(now, TimeSpan.FromMinutes(5));

        notification.MarkFailed(
            "Graph unavailable",
            now,
            maxAttempts: 5,
            retryDelay: TimeSpan.FromMinutes(2));

        Assert.Equal(EmailNotificationStatus.Pending, notification.Status);
        Assert.Equal(now.AddMinutes(2), notification.NextAttemptAtUtc);
        Assert.Equal("Graph unavailable", notification.LastError);
    }

    [Fact]
    public void MaximumAttempts_MarksFailedAndAdminRetryResetsState()
    {
        var now = new DateTime(2026, 7, 25, 1, 0, 0, DateTimeKind.Utc);
        var notification = Create(now);
        notification.Claim(now, TimeSpan.FromMinutes(5));
        notification.MarkFailed(
            "Permission denied",
            now,
            maxAttempts: 1,
            retryDelay: TimeSpan.FromMinutes(1));

        Assert.Equal(EmailNotificationStatus.Failed, notification.Status);

        notification.Retry(now.AddMinutes(3));

        Assert.Equal(EmailNotificationStatus.Pending, notification.Status);
        Assert.Equal(0, notification.AttemptCount);
        Assert.Null(notification.LastError);
    }

    [Fact]
    public void PendingNotification_CannotBeMarkedSentWithoutClaim()
    {
        var notification = Create(DateTime.UtcNow);

        Assert.Throws<DomainException>(() =>
            notification.MarkSent(DateTime.UtcNow));
    }

    private static EmailNotification Create(DateTime createdAtUtc) =>
        new(
            null,
            null,
            "approver@example.com",
            "ApprovalRequested",
            "待簽核",
            "<p>請處理</p>",
            createdAtUtc);
}
