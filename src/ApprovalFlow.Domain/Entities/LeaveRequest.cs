using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Domain.Entities;

public sealed class LeaveRequest
{
    private LeaveRequest() { }

    public LeaveRequest(Guid formRequestId)
    {
        FormRequestId = formRequestId;
    }

    public LeaveRequest(
        Guid formRequestId,
        LeaveType leaveType,
        DateTime startAtUtc,
        DateTime endAtUtc,
        decimal leaveHours,
        string reason,
        Guid delegateUserId)
        : this(formRequestId)
    {
        Update(leaveType, startAtUtc, endAtUtc, leaveHours, reason, delegateUserId);
    }

    public Guid FormRequestId { get; private set; }
    public FormRequest FormRequest { get; private set; } = null!;
    public LeaveType? LeaveType { get; private set; }
    public DateTime? StartAtUtc { get; private set; }
    public DateTime? EndAtUtc { get; private set; }
    public decimal? LeaveHours { get; private set; }
    public string? Reason { get; private set; }
    public Guid? DelegateUserId { get; private set; }
    public UserProfile? DelegateUser { get; private set; }

    public void Update(
        LeaveType? leaveType,
        DateTime? startAtUtc,
        DateTime? endAtUtc,
        decimal? leaveHours,
        string? reason,
        Guid? delegateUserId)
    {
        if (startAtUtc is not null && endAtUtc is not null && endAtUtc <= startAtUtc)
        {
            throw new DomainException("Leave end time must be after start time.");
        }

        if (leaveHours is not null && leaveHours <= 0)
        {
            throw new DomainException("Leave hours must be greater than zero.");
        }

        LeaveType = leaveType;
        StartAtUtc = startAtUtc is null ? null : DateTime.SpecifyKind(startAtUtc.Value, DateTimeKind.Utc);
        EndAtUtc = endAtUtc is null ? null : DateTime.SpecifyKind(endAtUtc.Value, DateTimeKind.Utc);
        LeaveHours = leaveHours;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        DelegateUserId = delegateUserId;
    }
}
