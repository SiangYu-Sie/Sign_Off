namespace ApprovalFlow.Contracts;

public sealed record ApprovalCommandRequest(string? Comment);

public sealed record DelegateApprovalTaskRequest(
    Guid DelegateUserId,
    string? Comment);

public sealed record ApprovalCommandResponse(
    Guid TaskId,
    string TaskStatus,
    Guid RequestId,
    string RequestStatus,
    Guid? NextTaskId,
    bool Replayed,
    string RowVersion);

public sealed record ApprovalTaskListResponse(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<ApprovalTaskSummaryResponse> Items);

public sealed record ApprovalTaskSummaryResponse(
    Guid TaskId,
    Guid RequestId,
    string RequestNo,
    string RequestType,
    string RequestStatus,
    string ApplicantName,
    int Round,
    int Sequence,
    string StepName,
    string TaskStatus,
    DateTime CreatedAtUtc,
    DateTime? DueAtUtc,
    DateTime? CompletedAtUtc,
    string RowVersion,
    Guid? WorkflowStepId,
    Guid? DelegatedFromTaskId,
    Guid? ResubmittedFromTaskId,
    bool RestartedForConditionChange,
    DateTime? ActivatedAtUtc = null);

public sealed record RequestTimelineResponse(
    Guid RequestId,
    string RequestNo,
    string RequestType,
    string RequestStatus,
    string? WorkflowName,
    int? WorkflowVersion,
    int CurrentRound,
    IReadOnlyList<ApprovalRoundResponse> Rounds,
    Guid? LastReturnedTaskId,
    IReadOnlyList<WorkflowAssigneeHandoffResponse>? AssigneeHandoffs = null,
    RequestWithdrawalResponse? Withdrawal = null);

public sealed record WorkflowAssigneeHandoffResponse(Guid PreviousUserId, string PreviousUserName,
    Guid SuccessorUserId, string SuccessorUserName, Guid ActorId, string ActorName,
    string Reason, DateTime CreatedAtUtc);

public sealed record ApprovalRoundResponse(
    int Round,
    IReadOnlyList<ApprovalTimelineTaskResponse> Tasks);

public sealed record ApprovalTimelineTaskResponse(
    Guid TaskId,
    int Sequence,
    string StepName,
    Guid AssigneeId,
    string AssigneeName,
    string Status,
    DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc,
    IReadOnlyList<ApprovalActionResponse> Actions,
    Guid? WorkflowStepId,
    Guid? DelegatedFromTaskId,
    Guid? ResubmittedFromTaskId,
    bool RestartedForConditionChange,
    DateTime? ActivatedAtUtc = null,
    DateTime? DueAtUtc = null,
    Guid? ScheduledProxySettingId = null,
    Guid? ScheduledProxyOriginalUserId = null,
    string? ScheduledProxyOriginalUserName = null,
    string? ScheduledProxyDecision = null);

public sealed record ApprovalActionResponse(
    Guid ActionId,
    string ActionType,
    Guid ActorId,
    string ActorName,
    Guid? PrincipalId,
    string? PrincipalName,
    string? Comment,
    DateTime CreatedAtUtc);
