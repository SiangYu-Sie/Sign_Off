using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Domain.Entities;

public sealed class ApprovalTask
{
    private ApprovalTask() { }

    public ApprovalTask(
        Guid workflowInstanceId,
        Guid assigneeId,
        int sequence,
        DateTime createdAtUtc,
        DateTime? dueAtUtc = null,
        int round = 1,
        bool isActive = true,
        string stepName = "簽核",
        Guid? workflowStepId = null)
    {
        Id = Guid.NewGuid();
        WorkflowInstanceId = workflowInstanceId;
        WorkflowStepId = workflowStepId;
        AssigneeId = assigneeId;
        Sequence = sequence;
        Round = round;
        StepName = stepName.Trim();
        Status = isActive
            ? ApprovalTaskStatus.Pending
            : ApprovalTaskStatus.Waiting;
        CreatedAtUtc = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
        ActivatedAtUtc = isActive ? CreatedAtUtc : null;
        DueAtUtc = !isActive || dueAtUtc is null
            ? null
            : DateTime.SpecifyKind(dueAtUtc.Value, DateTimeKind.Utc);
    }

    public Guid Id { get; private set; }
    public Guid WorkflowInstanceId { get; private set; }
    public WorkflowInstance WorkflowInstance { get; private set; } = null!;
    public Guid? WorkflowStepId { get; private set; }
    public WorkflowStep? WorkflowStep { get; private set; }
    public Guid? DelegatedFromTaskId { get; private set; }
    public ApprovalTask? DelegatedFromTask { get; private set; }
    public Guid? ResubmittedFromTaskId { get; private set; }
    public ApprovalTask? ResubmittedFromTask { get; private set; }
    public bool RestartedForConditionChange { get; private set; }

    public Guid AssigneeId { get; private set; }
    public UserProfile Assignee { get; private set; } = null!;
    public int Sequence { get; private set; }
    public int Round { get; private set; }
    public string StepName { get; private set; } = string.Empty;
    public ApprovalTaskStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? DueAtUtc { get; private set; }
    public DateTime? ActivatedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public Guid? ScheduledProxySettingId { get; private set; }
    public Guid? ScheduledProxyOriginalUserId { get; private set; }
    public string? ScheduledProxyDecision { get; private set; }
    public void RecordScheduledProxy(Guid settingId, Guid originalUserId, UserProfile? proxy, string decision)
    {
        if (Status != ApprovalTaskStatus.Pending || ActivatedAtUtc is null || ScheduledProxySettingId is not null
            || settingId == Guid.Empty || originalUserId != AssigneeId || proxy?.Id == originalUserId)
            throw new DomainException("期間代理只能在關卡啟用時套用一次。");
        ScheduledProxySettingId = settingId; ScheduledProxyOriginalUserId = originalUserId; ScheduledProxyDecision = decision;
        if (proxy is not null) { AssigneeId = proxy.Id; Assignee = proxy; }
    }
    public ICollection<ApprovalAction> Actions { get; private set; } = [];

    public void RecordResubmission(ApprovalTask returnedTask, bool restartedForConditionChange)
    {
        if (ResubmittedFromTaskId is not null || returnedTask.WorkflowInstanceId != WorkflowInstanceId
            || returnedTask.Round + 1 != Round || returnedTask.Status != ApprovalTaskStatus.Returned
            || returnedTask.WorkflowStepId is null || WorkflowStepId is null
            || (!restartedForConditionChange && returnedTask.WorkflowStepId != WorkflowStepId))
            throw new DomainException("A resubmission must reference the previous round's returned task.");
        ResubmittedFromTaskId = returnedTask.Id;
        RestartedForConditionChange = restartedForConditionChange;
    }

    public void Activate(DateTime? activatedAtUtc = null, DateTime? dueAtUtc = null)
    {
        if (Status != ApprovalTaskStatus.Waiting)
        {
            throw new DomainException("Only a waiting approval task can be activated.");
        }

        Status = ApprovalTaskStatus.Pending;
        ActivatedAtUtc = DateTime.SpecifyKind(activatedAtUtc ?? DateTime.UtcNow, DateTimeKind.Utc);
        DueAtUtc = dueAtUtc is null ? null : DateTime.SpecifyKind(dueAtUtc.Value, DateTimeKind.Utc);
    }

    public ApprovalAction Approve(
        Guid actorId,
        string? comment,
        string idempotencyKey,
        DateTime occurredAtUtc)
    {
        EnsurePending(actorId);
        EnsureIdempotencyKey(idempotencyKey);
        Status = ApprovalTaskStatus.Approved;
        CompletedAtUtc = DateTime.SpecifyKind(occurredAtUtc, DateTimeKind.Utc);
        return ApprovalAction.Create(
            Id,
            actorId,
            null,
            ApprovalActionType.Approve,
            comment,
            idempotencyKey,
            occurredAtUtc);
    }

    public ApprovalAction Return(
        Guid actorId,
        string reason,
        string idempotencyKey,
        DateTime occurredAtUtc)
    {
        EnsurePending(actorId);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        EnsureIdempotencyKey(idempotencyKey);
        Status = ApprovalTaskStatus.Returned;
        CompletedAtUtc = DateTime.SpecifyKind(occurredAtUtc, DateTimeKind.Utc);
        return ApprovalAction.Create(
            Id,
            actorId,
            null,
            ApprovalActionType.Return,
            reason,
            idempotencyKey,
            occurredAtUtc);
    }

    public ApprovalAction Reject(
        Guid actorId,
        string reason,
        string idempotencyKey,
        DateTime occurredAtUtc)
    {
        EnsurePending(actorId);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        EnsureIdempotencyKey(idempotencyKey);
        Status = ApprovalTaskStatus.Rejected;
        CompletedAtUtc = DateTime.SpecifyKind(occurredAtUtc, DateTimeKind.Utc);
        return ApprovalAction.Create(
            Id,
            actorId,
            null,
            ApprovalActionType.Reject,
            reason,
            idempotencyKey,
            occurredAtUtc);
    }

    public ApprovalAction Delegate(
        Guid actorId,
        Guid delegateUserId,
        string? comment,
        string idempotencyKey,
        DateTime occurredAtUtc)
    {
        EnsurePending(actorId);
        if (delegateUserId == actorId)
        {
            throw new DomainException("An approval task cannot be delegated to the current assignee.");
        }

        EnsureIdempotencyKey(idempotencyKey);
        Status = ApprovalTaskStatus.Delegated;
        CompletedAtUtc = DateTime.SpecifyKind(occurredAtUtc, DateTimeKind.Utc);
        return ApprovalAction.Create(
            Id,
            actorId,
            delegateUserId,
            ApprovalActionType.Delegate,
            comment,
            idempotencyKey,
            occurredAtUtc);
    }

    public ApprovalTask CreateDelegatedTask(Guid assigneeId, DateTime createdAtUtc)
    {
        if (Status != ApprovalTaskStatus.Delegated || assigneeId == Guid.Empty || assigneeId == AssigneeId)
            throw new DomainException("A delegated task must identify a different assignee.");
        return new ApprovalTask(WorkflowInstanceId, assigneeId, Sequence, createdAtUtc,
            DueAtUtc, Round, true, StepName, WorkflowStepId) { DelegatedFromTaskId = Id, ActivatedAtUtc = ActivatedAtUtc };
    }

    public void Cancel(DateTime occurredAtUtc)
    {
        if (Status is not (ApprovalTaskStatus.Pending or ApprovalTaskStatus.Waiting))
        {
            return;
        }

        Status = ApprovalTaskStatus.Cancelled;
        CompletedAtUtc = DateTime.SpecifyKind(occurredAtUtc, DateTimeKind.Utc);
    }

    public (ApprovalAction Action, ApprovalTask Replacement) HandOff(Guid administratorId,
        Guid successorId, string reason, DateTime now)
    {
        if (Status is not (ApprovalTaskStatus.Pending or ApprovalTaskStatus.Waiting)
            || successorId == Guid.Empty || successorId == AssigneeId)
            throw new DomainException("只有未完成工作可以交接給不同的人員。");
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        var replacement = new ApprovalTask(WorkflowInstanceId, successorId, Sequence, now,
            DueAtUtc, Round, Status == ApprovalTaskStatus.Pending, StepName, WorkflowStepId)
            { DelegatedFromTaskId = Id, ActivatedAtUtc = ActivatedAtUtc };
        Status = ApprovalTaskStatus.Delegated;
        CompletedAtUtc = DateTime.SpecifyKind(now, DateTimeKind.Utc);
        var action = ApprovalAction.Create(Id, administratorId, successorId, ApprovalActionType.HandOff,
            reason, "handoff:" + Guid.NewGuid().ToString("N"), now);
        return (action, replacement);
    }

    private void EnsurePending(Guid actorId)
    {
        if (Status != ApprovalTaskStatus.Pending)
        {
            throw new DomainException("This approval task has already been processed.");
        }

        if (actorId != AssigneeId)
        {
            throw new DomainException("Only the assigned approver can process this task.");
        }
    }

    private static void EnsureIdempotencyKey(string idempotencyKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
    }
}
