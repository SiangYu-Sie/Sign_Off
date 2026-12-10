using ApprovalFlow.Domain.Common;

namespace ApprovalFlow.Domain.Entities;

public sealed class ScheduledApprovalProxy
{
    private ScheduledApprovalProxy() { }
    public ScheduledApprovalProxy(Guid principalId, Guid proxyId, DateOnly startDate, DateOnly endDate, string reason, DateTime now)
    {
        if (principalId == Guid.Empty || proxyId == Guid.Empty || principalId == proxyId)
            throw new DomainException("原簽核人與代理人須為不同人員。");
        if (endDate < startDate) throw new DomainException("截止日不可早於起始日。");
        Id = Guid.NewGuid(); PrincipalId = principalId; ProxyId = proxyId; StartDate = startDate; EndDate = endDate;
        Reason = RequireReason(reason); CreatedAtUtc = DateTime.SpecifyKind(now, DateTimeKind.Utc);
    }
    public Guid Id { get; private set; }
    public Guid PrincipalId { get; private set; }
    public Guid ProxyId { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public string Reason { get; private set; } = "";
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? CancelledAtUtc { get; private set; }
    public string? CancellationReason { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public void Cancel(string reason, DateTime now)
    {
        if (CancelledAtUtc is not null) throw new DomainException("代理設定已取消。");
        CancellationReason = RequireReason(reason); CancelledAtUtc = DateTime.SpecifyKind(now, DateTimeKind.Utc);
    }
    private static string RequireReason(string? reason) => string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500
        ? throw new DomainException("請填寫 500 字元以內的原因。") : reason.Trim();
}
