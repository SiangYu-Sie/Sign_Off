using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Domain.Entities;

public sealed class FormVersion
{
    private FormVersion() { }

    public FormVersion(Guid formDefinitionId, int versionNumber, DateTime createdAtUtc, string name, string? description)
    {
        if (versionNumber < 1) throw new DomainException("Form version number must be positive.");
        Name = FormDefinition.Require(name, nameof(name), 120);
        Description = FormDefinition.Normalize(description, 500);
        Id = Guid.NewGuid();
        FormDefinitionId = formDefinitionId;
        VersionNumber = versionNumber;
        Status = FormVersionStatus.Draft;
        CreatedAtUtc = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
    }

    public Guid Id { get; private set; }
    public Guid FormDefinitionId { get; private set; }
    public FormDefinition FormDefinition { get; private set; } = null!;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public ICollection<FormWorkflowBinding> WorkflowBindings { get; private set; } = [];
    public int VersionNumber { get; private set; }
    public FormVersionStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? PublishedAtUtc { get; private set; }
    public ICollection<FormField> Fields { get; private set; } = [];

    public void Publish(DateTime publishedAtUtc)
    {
        if (Status != FormVersionStatus.Draft)
            throw new DomainException("Only a draft form version can be published.");
        if (Fields.Count == 0)
            throw new DomainException("A form must contain at least one field.");
        Status = FormVersionStatus.Published;
        PublishedAtUtc = DateTime.SpecifyKind(publishedAtUtc, DateTimeKind.Utc);
    }

    public void Retire()
    {
        if (Status == FormVersionStatus.Published) Status = FormVersionStatus.Retired;
    }
}
