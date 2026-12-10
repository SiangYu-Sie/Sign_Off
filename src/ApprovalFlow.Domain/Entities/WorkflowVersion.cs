using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Domain.Entities;

public sealed class WorkflowVersion
{
    private WorkflowVersion() { }

    public WorkflowVersion(
        Guid workflowDefinitionId,
        int versionNumber,
        DateTime createdAtUtc)
    {
        if (versionNumber < 1)
        {
            throw new DomainException("Workflow version number must be positive.");
        }

        Id = Guid.NewGuid();
        WorkflowDefinitionId = workflowDefinitionId;
        VersionNumber = versionNumber;
        Status = WorkflowVersionStatus.Draft;
        CreatedAtUtc = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
    }

    public Guid Id { get; private set; }
    public Guid WorkflowDefinitionId { get; private set; }
    public WorkflowDefinition WorkflowDefinition { get; private set; } = null!;
    public int VersionNumber { get; private set; }
    public WorkflowVersionStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? PublishedAtUtc { get; private set; }
    public ICollection<WorkflowStep> Steps { get; private set; } = [];

    public void Publish(DateTime publishedAtUtc)
    {
        if (Status != WorkflowVersionStatus.Draft)
        {
            throw new DomainException("Only a draft workflow version can be published.");
        }

        if (Steps.Count == 0)
        {
            throw new DomainException("A workflow must contain at least one step.");
        }

        Status = WorkflowVersionStatus.Published;
        PublishedAtUtc = DateTime.SpecifyKind(publishedAtUtc, DateTimeKind.Utc);
    }

    public void Retire()
    {
        if (Status == WorkflowVersionStatus.Published)
        {
            Status = WorkflowVersionStatus.Retired;
        }
    }
}
