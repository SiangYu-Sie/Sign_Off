namespace ApprovalFlow.Contracts;

public sealed record RequestLifecycleCommandRequest(string Reason);

public sealed record RequestLifecycleResponse(Guid RequestId, string Status, string RowVersion,
    bool CanDeleteDraft, bool CanWithdraw);

public sealed record RequestWithdrawalResponse(Guid ActorId, string ActorName, string Reason, DateTime OccurredAtUtc);
