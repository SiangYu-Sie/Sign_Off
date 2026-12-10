namespace ApprovalFlow.Contracts;

public sealed record FormFieldInput(
    string Key,
    string Label,
    string FieldType,
    bool IsRequired,
    bool IsWorkflowReadable,
    string? HelpText,
    IReadOnlyList<string>? Options);

public sealed record CreateFormDefinitionRequest(
    string Code,
    string Name,
    string? Description,
    IReadOnlyList<FormFieldInput> Fields,
    IReadOnlyList<Guid>? WorkflowDefinitionIds,
    Guid? DefaultWorkflowDefinitionId);

public sealed record CreateFormVersionRequest(
    string Name,
    string? Description,
    IReadOnlyList<FormFieldInput> Fields,
    IReadOnlyList<Guid>? WorkflowDefinitionIds,
    Guid? DefaultWorkflowDefinitionId);

public sealed record FormFieldResponse(
    Guid Id,
    int Sequence,
    string Key,
    string Label,
    string FieldType,
    bool IsRequired,
    bool IsWorkflowReadable,
    string? HelpText,
    IReadOnlyList<string> Options);

public sealed record FormVersionResponse(
    Guid Id,
    int VersionNumber,
    string Status,
    DateTime CreatedAtUtc,
    DateTime? PublishedAtUtc,
    IReadOnlyList<FormFieldResponse> Fields,
    string Name,
    string? Description,
    IReadOnlyList<FormWorkflowBindingResponse> Workflows,
    string DefinitionRowVersion);

public sealed record FormWorkflowBindingResponse(
    Guid WorkflowDefinitionId,
    string WorkflowName,
    bool IsDefault,
    bool IsSelectable,
    bool IsAvailable);

public sealed record FormDefinitionResponse(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    IReadOnlyList<FormVersionResponse> Versions,
    IReadOnlyList<FormWorkflowBindingResponse> Workflows,
    string RowVersion);

public sealed record AvailableFormResponse(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    int PublishedVersion,
    Guid FormVersionId,
    IReadOnlyList<FormFieldResponse> Fields,
    IReadOnlyList<FormWorkflowBindingResponse> Workflows);

public sealed record SaveDynamicFormDraftRequest(
    Guid FormDefinitionId,
    Guid? WorkflowDefinitionId,
    IReadOnlyDictionary<string, object?> Values,
    Guid? FormVersionId = null);

public sealed record DynamicFormRequestResponse(
    Guid Id,
    string RequestNo,
    string Status,
    int Version,
    Guid FormDefinitionId,
    Guid FormVersionId,
    string FormCode,
    string FormName,
    int FormVersion,
    Guid? WorkflowDefinitionId,
    IReadOnlyDictionary<string, object?> Values,
    IReadOnlyList<AttachmentResponse> Attachments,
    string RowVersion,
    string? Description,
    IReadOnlyList<FormFieldResponse> Fields,
    IReadOnlyList<FormWorkflowBindingResponse> Workflows);
