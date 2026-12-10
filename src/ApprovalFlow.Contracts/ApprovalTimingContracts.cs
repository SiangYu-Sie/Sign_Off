namespace ApprovalFlow.Contracts;

public sealed record WorkingDateOverrideInput(DateOnly Date, bool IsWorkingDay, string Reason);
public sealed record UpdateApprovalTimingRequest(int DeadlineDays, bool UseWorkingDays, int[]? WorkingDays,
    WorkingDateOverrideInput[]? DateOverrides, bool RemindersEnabled, int ReminderIntervalHours, string? ChangeReason, bool EscalationsEnabled = false);
public sealed record ApprovalTimingSettingsResponse(int DeadlineDays, bool UseWorkingDays, int[] WorkingDays,
    IReadOnlyList<WorkingDateOverrideInput> DateOverrides, bool RemindersEnabled, int ReminderIntervalHours,
    string RowVersion, DateTime UpdatedAtUtc, string TimeZone = "Asia/Taipei", bool AutomaticRemindersAvailable = true,
    bool EmailDeliveryEnabled = false, bool EscalationsEnabled = false);
