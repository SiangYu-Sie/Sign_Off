using ApprovalFlow.Domain.Scheduling;

namespace ApprovalFlow.Domain.Entities;

public sealed class ApprovalTimingSettings
{
    public int Id { get; private set; } = 1;
    public string PolicyJson { get; private set; } = ApprovalTimingPolicy.Default.ToJson();
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public void Update(ApprovalTimingPolicy policy, DateTime now)
    {
        PolicyJson = policy.ToJson();
        UpdatedAtUtc = DateTime.SpecifyKind(now, DateTimeKind.Utc);
    }
}
