using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.UnitTests.Domain;

public sealed class ApprovalTaskTests
{
    [Fact]
    public void Approve_ChangesStatusAndCreatesImmutableAction()
    {
        var assigneeId = Guid.NewGuid();
        var occurredAtUtc = new DateTime(2026, 7, 24, 1, 0, 0, DateTimeKind.Utc);
        var task = new ApprovalTask(Guid.NewGuid(), assigneeId, 1, occurredAtUtc.AddDays(-1));

        var action = task.Approve(
            assigneeId,
            "同意",
            "approve-001",
            occurredAtUtc);

        Assert.Equal(ApprovalTaskStatus.Approved, task.Status);
        Assert.Equal(ApprovalActionType.Approve, action.ActionType);
        Assert.Equal("同意", action.Comment);
        Assert.Equal("approve-001", action.IdempotencyKey);
        Assert.Equal(occurredAtUtc, task.CompletedAtUtc);
    }

    [Fact]
    public void Approve_RejectsNonAssignee()
    {
        var task = new ApprovalTask(
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            DateTime.UtcNow);

        Assert.Throws<DomainException>(() =>
            task.Approve(
                Guid.NewGuid(),
                null,
                "approve-002",
                DateTime.UtcNow));
    }

    [Fact]
    public void Return_RequiresReason()
    {
        var assigneeId = Guid.NewGuid();
        var task = new ApprovalTask(Guid.NewGuid(), assigneeId, 1, DateTime.UtcNow);

        Assert.Throws<ArgumentException>(() =>
            task.Return(
                assigneeId,
                " ",
                "return-001",
                DateTime.UtcNow));
    }

    [Fact]
    public void Activate_ChangesWaitingTaskToPending()
    {
        var task = new ApprovalTask(
            Guid.NewGuid(),
            Guid.NewGuid(),
            2,
            DateTime.UtcNow,
            round: 1,
            isActive: false);

        task.Activate();

        Assert.Equal(ApprovalTaskStatus.Pending, task.Status);
    }

    [Fact]
    public void Reject_CompletesTaskAndPreservesReason()
    {
        var assigneeId = Guid.NewGuid();
        var task = new ApprovalTask(
            Guid.NewGuid(),
            assigneeId,
            1,
            DateTime.UtcNow);

        var action = task.Reject(
            assigneeId,
            "預算不足",
            "reject-001",
            DateTime.UtcNow);

        Assert.Equal(ApprovalTaskStatus.Rejected, task.Status);
        Assert.Equal(ApprovalActionType.Reject, action.ActionType);
        Assert.Equal("預算不足", action.Comment);
    }

    [Fact]
    public void Delegate_CompletesOriginalTaskAndRecordsDelegate()
    {
        var assigneeId = Guid.NewGuid();
        var delegateId = Guid.NewGuid();
        var task = new ApprovalTask(
            Guid.NewGuid(),
            assigneeId,
            1,
            DateTime.UtcNow);

        var action = task.Delegate(
            assigneeId,
            delegateId,
            "請代簽",
            "delegate-001",
            DateTime.UtcNow);

        Assert.Equal(ApprovalTaskStatus.Delegated, task.Status);
        Assert.Equal(delegateId, action.PrincipalId);
        Assert.Equal(ApprovalActionType.Delegate, action.ActionType);
    }
}
