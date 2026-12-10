namespace ApprovalFlow.Contracts;

public sealed record CreateScheduledProxyRequest(Guid PrincipalId, Guid ProxyId, DateOnly StartDate, DateOnly EndDate, string Reason);
public sealed record CancelScheduledProxyRequest(string Reason);
public sealed record ScheduledProxyResponse(Guid Id, Guid PrincipalId, string PrincipalName, Guid ProxyId, string ProxyName,
    DateOnly StartDate, DateOnly EndDate, string Reason, string Status, string? CancellationReason, string RowVersion);
public sealed record ScheduledProxyListResponse(int Page, int PageSize, int TotalCount, IReadOnlyList<ScheduledProxyResponse> Items);
