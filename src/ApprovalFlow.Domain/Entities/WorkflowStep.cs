using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Domain.Entities;

public sealed class WorkflowStep
{
    private WorkflowStep() { }

    public WorkflowStep(
        Guid workflowVersionId,
        int sequence,
        string name,
        WorkflowAssigneeType assigneeType,
        Guid? assigneeUserId)
    {
        if (sequence < 1)
        {
            throw new DomainException("Workflow step sequence must be positive.");
        }

        if (assigneeType == WorkflowAssigneeType.SpecificUser
            && assigneeUserId is null)
        {
            throw new DomainException("A specific-user step must identify its approver.");
        }

        Id = Guid.NewGuid();
        WorkflowVersionId = workflowVersionId;
        Sequence = sequence;
        Name = Require(name, 120);
        AssigneeType = assigneeType;
        AssigneeUserId = assigneeType == WorkflowAssigneeType.SpecificUser
            ? assigneeUserId
            : null;
    }

    public Guid Id { get; private set; }
    public Guid WorkflowVersionId { get; private set; }
    public WorkflowVersion WorkflowVersion { get; private set; } = null!;
    public int Sequence { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public WorkflowAssigneeType AssigneeType { get; private set; }
    public Guid? AssigneeUserId { get; private set; }
    public UserProfile? AssigneeUser { get; private set; }
    public ICollection<WorkflowCondition> Conditions { get; private set; } = [];

    private static string Require(string value, int maxLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var normalized = value.Trim();
        return normalized.Length <= maxLength
            ? normalized
            : throw new DomainException($"Step name cannot exceed {maxLength} characters.");
    }
}
