using ApprovalFlow.Domain.Common;

namespace ApprovalFlow.Domain.Entities;

// An explicit administrative exception to immutable first-submission assignments.
public sealed class WorkflowAssigneeHandoff
{
    private WorkflowAssigneeHandoff() { }

    public WorkflowAssigneeHandoff(Guid workflowInstanceId, Guid previousUserId, Guid successorUserId,
        Guid actorId, string reason, DateTime createdAtUtc)
    {
        if (previousUserId == Guid.Empty || successorUserId == Guid.Empty || previousUserId == successorUserId)
            throw new DomainException("交接必須指定不同的接手人。");
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (reason.Trim().Length > 500) throw new DomainException("交接原因不可超過 500 字元。");
        Id = Guid.NewGuid();
        WorkflowInstanceId = workflowInstanceId;
        PreviousUserId = previousUserId;
        SuccessorUserId = successorUserId;
        ActorId = actorId;
        Reason = reason.Trim();
        CreatedAtUtc = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
    }

    public Guid Id { get; private set; }
    public Guid WorkflowInstanceId { get; private set; }
    public WorkflowInstance WorkflowInstance { get; private set; } = null!;
    public Guid PreviousUserId { get; private set; }
    public Guid SuccessorUserId { get; private set; }
    public Guid ActorId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
}
