namespace ApprovalFlow.Contracts;

public sealed record RecordAttendancePunchRequest(string? Type);

public sealed record AttendancePunchEventResponse(
    Guid Id,
    string Type,
    DateTime OccurredAtUtc,
    string Source,
    bool Replayed);

public sealed record AttendanceOverviewResponse(
    DateOnly FromDate,
    DateOnly ToDate,
    string SuggestedNextType,
    IReadOnlyList<AttendancePunchEventResponse> Events);

public sealed record SaveAttendanceShiftRequest(string Code, string Name, string? StartTime,
    string? EndTime, int? BreakMinutes, bool IsFlexible, bool IsOvernight,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo, string? Notes, string ChangeReason);

public sealed record UpdateAttendanceShiftPeriodRequest(DateOnly? EffectiveTo, string ChangeReason);

public sealed record AttendanceShiftResponse(Guid Id, string Code, int Revision, string Name,
    string? StartTime, string? EndTime, int? BreakMinutes, bool IsFlexible, bool IsOvernight,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo, string? Notes, string RowVersion);

public sealed record SaveAttendanceScheduleRequest(Guid EmployeeId, Guid ShiftTemplateId,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo, string? Notes, string ChangeReason);

public sealed record UpdateAttendanceScheduleRequest(Guid ShiftTemplateId, DateOnly EffectiveFrom,
    DateOnly? EffectiveTo, string? Notes, string ChangeReason);

public sealed record CancelAttendanceScheduleRequest(string ChangeReason);

public sealed record AttendanceScheduleResponse(Guid Id, Guid EmployeeId, string EmployeeNumber,
    string EmployeeName, string DepartmentName, Guid ShiftTemplateId, string ShiftCode,
    int ShiftRevision, string ShiftName, DateOnly EffectiveFrom, DateOnly? EffectiveTo,
    string? Notes, bool IsCancelled, string? CancellationReason, string RowVersion);

public sealed record AttendanceHrEmployeeResponse(Guid Id, string EmployeeNumber,
    string DisplayName, string DepartmentName, string? ManagerName);
