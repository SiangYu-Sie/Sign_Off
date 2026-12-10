namespace ApprovalFlow.Contracts;

public sealed record WorkflowConditionInput(
    string FieldKey,
    string Operator,
    string? ComparisonValue);

public sealed record WorkflowStepInput(
    string Name,
    string AssigneeType,
    Guid? AssigneeUserId,
    IReadOnlyList<WorkflowConditionInput>? Conditions);

public sealed record CreateWorkflowRequest(
    string Code,
    string Name,
    string FormType,
    string? Description,
    bool IsDefault,
    bool IsSelectable,
    IReadOnlyList<WorkflowStepInput> Steps);

public sealed record CreateWorkflowVersionRequest(
    string Name,
    string? Description,
    bool IsDefault,
    bool IsSelectable,
    IReadOnlyList<WorkflowStepInput> Steps);

public sealed record WorkflowConditionResponse(
    Guid Id,
    string FieldKey,
    string Operator,
    string? ComparisonValue);

public sealed record WorkflowStepResponse(
    Guid Id,
    int Sequence,
    string Name,
    string AssigneeType,
    Guid? AssigneeUserId,
    string? AssigneeUserName,
    IReadOnlyList<WorkflowConditionResponse> Conditions);

public sealed record WorkflowVersionResponse(
    Guid Id,
    int VersionNumber,
    string Status,
    DateTime CreatedAtUtc,
    DateTime? PublishedAtUtc,
    IReadOnlyList<WorkflowStepResponse> Steps,
    string DefinitionRowVersion);

public sealed record WorkflowDefinitionResponse(
    Guid Id,
    string Code,
    string Name,
    string FormType,
    string? Description,
    bool IsDefault,
    bool IsSelectable,
    bool IsActive,
    IReadOnlyList<WorkflowVersionResponse> Versions,
    string RowVersion);

public sealed record AvailableWorkflowResponse(
    Guid Id,
    string Code,
    string Name,
    string FormType,
    string? Description,
    bool IsDefault,
    int PublishedVersion,
    IReadOnlyList<AvailableWorkflowStepResponse> Steps);

public sealed record AvailableWorkflowStepResponse(
    int Sequence,
    string Name,
    string AssigneeType,
    string? ConditionSummary);

public sealed record WorkflowFieldResponse(
    string Key,
    string DisplayName,
    string DataType,
    IReadOnlyList<string> Operators);
