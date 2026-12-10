namespace ApprovalFlow.Contracts;

public sealed record MyRequestListResponse(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<MyRequestSummaryResponse> Items);

public sealed record MyRequestSummaryResponse(
    Guid Id,
    string RequestNo,
    string RequestType,
    string Status,
    int Version,
    Guid DepartmentId,
    string DepartmentName,
    string? Description,
    decimal? TotalAmount,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    DateTime? SubmittedAtUtc,
    string RowVersion);

public sealed record SaveLeaveDraftRequest(
    string? LeaveType,
    DateTimeOffset? StartAt,
    DateTimeOffset? EndAt,
    string? Reason,
    Guid? DelegateUserId,
    Guid? WorkflowDefinitionId);

public sealed record LeaveRequestResponse(
    Guid Id,
    string RequestNo,
    string Status,
    int Version,
    string? LeaveType,
    DateTimeOffset? StartAt,
    DateTimeOffset? EndAt,
    decimal? LeaveHours,
    string? Reason,
    Guid? DelegateUserId,
    Guid? WorkflowDefinitionId,
    IReadOnlyList<AttachmentResponse> Attachments,
    string RowVersion);

public sealed record PurchaseItemRequest(
    string Name,
    string Specification,
    decimal Quantity,
    string Unit,
    decimal UnitPrice);

public sealed record SavePurchaseDraftRequest(
    string? Purpose,
    DateOnly? RequiredDate,
    string? VendorName,
    IReadOnlyList<PurchaseItemRequest>? Items,
    Guid? WorkflowDefinitionId);

public sealed record PurchaseItemResponse(
    Guid Id,
    int LineNo,
    string Name,
    string Specification,
    decimal Quantity,
    string Unit,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record PurchaseRequestResponse(
    Guid Id,
    string RequestNo,
    string Status,
    int Version,
    string? Purpose,
    DateOnly? RequiredDate,
    string? VendorName,
    decimal TotalAmount,
    Guid? WorkflowDefinitionId,
    IReadOnlyList<PurchaseItemResponse> Items,
    IReadOnlyList<AttachmentResponse> Attachments,
    string RowVersion);

public sealed record AttachmentResponse(
    Guid Id,
    string FileName,
    string ContentType,
    long Size,
    string ScanStatus);

public sealed record SubmitRequestResponse(
    Guid Id,
    string RequestNo,
    string Status,
    IReadOnlyList<ApprovalStepResponse> ApprovalSteps);

public sealed record ApprovalStepResponse(
    int Sequence,
    string StepName,
    Guid ApproverId,
    string ApproverName);
