namespace ApprovalFlow.Domain.Entities;

public sealed class FormWorkflowBinding
{
    private FormWorkflowBinding() { }

    public FormWorkflowBinding(
        FormVersion formVersion,
        WorkflowDefinition workflowDefinition,
        bool isDefault,
        bool isSelectable)
    {
        Id = Guid.NewGuid();
        FormVersionId = formVersion.Id;
        WorkflowName = workflowDefinition.Name;
        WorkflowDefinitionId = workflowDefinition.Id;
        WorkflowDefinition = workflowDefinition;
        IsDefault = isDefault;
        IsSelectable = isSelectable;
    }

    public Guid Id { get; private set; }
    public Guid FormVersionId { get; private set; }
    public FormVersion FormVersion { get; private set; } = null!;
    public Guid WorkflowDefinitionId { get; private set; }
    public WorkflowDefinition WorkflowDefinition { get; private set; } = null!;
    public string WorkflowName { get; private set; } = string.Empty;
    public bool IsDefault { get; private set; }
    public bool IsSelectable { get; private set; }
}
