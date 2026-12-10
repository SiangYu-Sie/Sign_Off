using ApprovalFlow.Domain.Common;

namespace ApprovalFlow.Domain.Entities;

public sealed class AttendanceScheduleAssignment
{
    private AttendanceScheduleAssignment() { }

    public AttendanceScheduleAssignment(Guid employeeId, Guid shiftTemplateId, DateOnly effectiveFrom,
        DateOnly? effectiveTo, Guid createdByUserId, string? notes, DateTime nowUtc)
    {
        Id = Guid.NewGuid();
        EmployeeId = employeeId;
        ShiftTemplateId = shiftTemplateId;
        CreatedByUserId = createdByUserId;
        CreatedAtUtc = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);
        UpdatePeriod(effectiveFrom, effectiveTo, notes);
    }

    public Guid Id { get; private set; }
    public Guid EmployeeId { get; private set; }
    public UserProfile Employee { get; private set; } = null!;
    public Guid ShiftTemplateId { get; private set; }
    public AttendanceShiftTemplate ShiftTemplate { get; private set; } = null!;
    public DateOnly EffectiveFrom { get; private set; }
    public DateOnly? EffectiveTo { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public UserProfile CreatedByUser { get; private set; } = null!;
    public DateTime CreatedAtUtc { get; private set; } = DateTime.UtcNow;
    public bool IsCancelled { get; private set; }
    public string? CancellationReason { get; private set; }
    public DateTime? CancelledAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public string? Notes { get; private set; }

    public void UpdatePeriod(DateOnly effectiveFrom, DateOnly? effectiveTo, string? notes)
    {
        if (effectiveTo is not null && effectiveTo < effectiveFrom)
            throw new DomainException("排班結束日不可早於開始日。");
        if ((notes?.Trim().Length ?? 0) > 500) throw new DomainException("備註最多 500 個字元。");
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void Cancel(string reason, DateTime nowUtc)
    {
        if (IsCancelled) throw new DomainException("此排班已取消。");
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
            throw new DomainException("取消原因必填且最多 500 個字元。");
        IsCancelled = true;
        CancellationReason = reason.Trim();
        CancelledAtUtc = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);
    }

    public void ChangeShiftTemplate(Guid shiftTemplateId) => ShiftTemplateId = shiftTemplateId;
}
