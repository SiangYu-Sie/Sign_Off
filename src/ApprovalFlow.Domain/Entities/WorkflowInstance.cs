using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Domain.Entities;

public sealed class WorkflowInstance
{
    private WorkflowInstance() { }

    public WorkflowInstance(
        Guid requestId,
        Guid workflowDefinitionId,
        Guid workflowVersionId,
        string workflowName,
        int definitionVersion,
        DateTime createdAtUtc)
    {
        Id = Guid.NewGuid();
        RequestId = requestId;
        WorkflowDefinitionId = workflowDefinitionId;
        WorkflowVersionId = workflowVersionId;
        WorkflowName = workflowName.Trim();
        DefinitionVersion = definitionVersion;
        Status = FormRequestStatus.InReview;
        CurrentRound = 1;
        CreatedAtUtc = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
    }

    public Guid Id { get; private set; }
    public Guid RequestId { get; private set; }
    public FormRequest Request { get; private set; } = null!;
    public Guid? WorkflowDefinitionId { get; private set; }
    public WorkflowDefinition? WorkflowDefinition { get; private set; }
    public Guid? WorkflowVersionId { get; private set; }
    public WorkflowVersion? WorkflowVersion { get; private set; }
    public string WorkflowName { get; private set; } = string.Empty;
    public int DefinitionVersion { get; private set; }
    public int CurrentRound { get; private set; }
    public FormRequestStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public string? DeadlinePolicyJson { get; private set; }

    public void CaptureDeadlinePolicy(string policyJson)
    {
        if (DeadlinePolicyJson is not null || CurrentRound != 1 || Status != FormRequestStatus.InReview)
            throw new DomainException("期限規則只能在首次送出時保存。");
        DeadlinePolicyJson = Scheduling.ApprovalTimingPolicy.FromJson(policyJson).ToJson();
    }
    public ICollection<ApprovalTask> Tasks { get; private set; } = [];
    public ICollection<WorkflowAssigneeHandoff> AssigneeHandoffs { get; private set; } = [];

    public Guid ResolveAssignee(Guid originalId)
    {
        var current = originalId;
        var visited = new HashSet<Guid>();
        while (true)
        {
            if (!visited.Add(current)) throw new DomainException("案件交接紀錄形成循環，請聯絡管理員確認。");
            var next = AssigneeHandoffs.SingleOrDefault(x => x.PreviousUserId == current);
            if (next is null) return current;
            current = next.SuccessorUserId;
        }
    }

    public WorkflowAssigneeHandoff HandOffAssignee(Guid previousId, Guid successorId,
        Guid actorId, string reason, DateTime now)
    {
        if (Status is not (FormRequestStatus.InReview or FormRequestStatus.Returned)
            || AssigneeHandoffs.Any(x => x.PreviousUserId == previousId)
            || ResolveAssignee(successorId) != successorId || ResolveAssignee(previousId) != previousId)
            throw new DomainException("案件已有不相容的交接紀錄，請先確認接手人。");
        var handoff = new WorkflowAssigneeHandoff(Id, previousId, successorId, actorId, reason, now);
        AssigneeHandoffs.Add(handoff);
        return handoff;
    }
    public Guid? LastReturnedTaskId { get; private set; }
    public ApprovalTask? LastReturnedTask { get; private set; }
    public bool ApproverSnapshotCaptured { get; private set; }
    public Guid? OriginalDirectManagerId { get; private set; }
    public Guid? OriginalDepartmentManagerId { get; private set; }
    public Guid? OriginalRootManagerId { get; private set; }
    public string? LastSubmittedConditionHash { get; private set; }

    public void RecordConditionSnapshot(string hash)
    {
        if (Status != FormRequestStatus.InReview || hash.Length != 64 || !hash.All(Uri.IsHexDigit))
            throw new DomainException("An active workflow requires a valid condition snapshot.");
        LastSubmittedConditionHash = hash;
    }

    public void CaptureApprovers(Guid? directManagerId, Guid? departmentManagerId, Guid? rootManagerId)
    {
        if (ApproverSnapshotCaptured || CurrentRound != 1 || Status != FormRequestStatus.InReview)
            throw new DomainException("Approver assignments can only be captured once on initial submission.");
        OriginalDirectManagerId = directManagerId;
        OriginalDepartmentManagerId = departmentManagerId;
        OriginalRootManagerId = rootManagerId;
        ApproverSnapshotCaptured = true;
    }

    public int StartNextRound()
    {
        if (Status != FormRequestStatus.Returned)
        {
            throw new DomainException("Only a returned workflow can start a new round.");
        }

        CurrentRound++;
        Status = FormRequestStatus.InReview;
        return CurrentRound;
    }

    public void MarkReturned(ApprovalTask? task = null)
    {
        if (task is not null && (task.WorkflowInstanceId != Id || task.Round != CurrentRound
            || task.Status != ApprovalTaskStatus.Returned))
            throw new DomainException("The return source must be a returned task in the current workflow round.");
        ChangeStatus(FormRequestStatus.InReview, FormRequestStatus.Returned);
        LastReturnedTaskId = task?.Id;
    }

    public void MarkRejected() => ChangeStatus(
        FormRequestStatus.InReview,
        FormRequestStatus.Rejected);

    public void MarkApproved() => ChangeStatus(
        FormRequestStatus.InReview,
        FormRequestStatus.Approved);

    public void MarkWithdrawn()
    {
        if (Status is not (FormRequestStatus.InReview or FormRequestStatus.Returned))
            throw new DomainException("只有未結案流程可以撤回。");
        Status = FormRequestStatus.Cancelled;
    }

    private void ChangeStatus(FormRequestStatus expected, FormRequestStatus next)
    {
        if (Status != expected)
        {
            throw new DomainException(
                $"Workflow must be {expected} before it can become {next}.");
        }

        Status = next;
    }
}
