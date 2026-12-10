using ApprovalFlow.Domain.Common;

namespace ApprovalFlow.Domain.Entities;

public sealed class AttendanceShiftTemplate
{
    private AttendanceShiftTemplate() { }

    public AttendanceShiftTemplate(string code, int revision, string name, TimeOnly? startTime,
        TimeOnly? endTime, int? breakMinutes, bool isFlexible, bool isOvernight,
        DateOnly effectiveFrom, DateOnly? effectiveTo, string? notes)
    {
        Id = Guid.NewGuid();
        Update(code, revision, name, startTime, endTime, breakMinutes, isFlexible, isOvernight,
            effectiveFrom, effectiveTo, notes);
    }

    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public int Revision { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public TimeOnly? StartTime { get; private set; }
    public TimeOnly? EndTime { get; private set; }
    public int? BreakMinutes { get; private set; }
    public bool IsFlexible { get; private set; }
    public bool IsOvernight { get; private set; }
    public DateOnly EffectiveFrom { get; private set; }
    public DateOnly? EffectiveTo { get; private set; }
    public string? Notes { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public void Update(string code, int revision, string name, TimeOnly? startTime, TimeOnly? endTime,
        int? breakMinutes, bool isFlexible, bool isOvernight, DateOnly effectiveFrom,
        DateOnly? effectiveTo, string? notes)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length > 30)
            throw new DomainException("班別代碼必填且最多 30 個字元。");
        if (revision < 1) throw new DomainException("班別版次必須大於零。");
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
            throw new DomainException("班別名稱必填且最多 100 個字元。");
        if (effectiveTo is not null && effectiveTo < effectiveFrom)
            throw new DomainException("班別結束生效日不可早於開始日。");
        if (isFlexible)
        {
            if (startTime is not null || endTime is not null || breakMinutes is not null || isOvernight)
                throw new DomainException("彈性班需留空固定上下班、休息分鐘及跨日設定，待制度確認後再設定工時規則。");
        }
        else
        {
            if (startTime is null || endTime is null || breakMinutes is null)
                throw new DomainException("固定班須設定上下班時間與休息分鐘。");
            if (breakMinutes < 0 || breakMinutes > 720)
                throw new DomainException("休息分鐘須介於 0 到 720 分鐘。");
            if (isOvernight != (endTime.Value <= startTime.Value))
                throw new DomainException("跨夜設定須與上下班時間先後一致。");
        }
        if ((notes?.Trim().Length ?? 0) > 500)
            throw new DomainException("備註最多 500 個字元。");

        Code = code.Trim().ToUpperInvariant();
        Revision = revision;
        Name = name.Trim();
        StartTime = startTime;
        EndTime = endTime;
        BreakMinutes = breakMinutes;
        IsFlexible = isFlexible;
        IsOvernight = isOvernight;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void SetEffectiveTo(DateOnly? effectiveTo)
    {
        if (effectiveTo is not null && effectiveTo < EffectiveFrom)
            throw new DomainException("班別結束生效日不可早於開始日。");
        EffectiveTo = effectiveTo;
    }
}
