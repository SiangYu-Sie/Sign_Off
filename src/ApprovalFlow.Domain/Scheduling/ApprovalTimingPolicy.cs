using System.Text.Json;
using ApprovalFlow.Domain.Common;

namespace ApprovalFlow.Domain.Scheduling;

public sealed record WorkingDateOverride(DateOnly Date, bool IsWorkingDay, string Reason);

public sealed record ApprovalTimingPolicy(int DeadlineDays, bool UseWorkingDays, int[] WorkingDays,
    WorkingDateOverride[] DateOverrides, bool RemindersEnabled, int ReminderIntervalHours, bool EscalationsEnabled = false)
{
    public static ApprovalTimingPolicy Default => new(3, false, [1, 2, 3, 4, 5], [], false, 24);

    public ApprovalTimingPolicy Validated()
    {
        if (DeadlineDays is < 1 or > 365) throw new DomainException("每關期限須為 1 至 365 天。");
        if (ReminderIntervalHours is < 1 or > 720) throw new DomainException("催簽間隔須為 1 至 720 小時。");
        if (EscalationsEnabled && !RemindersEnabled) throw new DomainException("啟用升級通知前須先啟用催簽。");
        if (WorkingDays is null || WorkingDays.Length is < 1 or > 7 || WorkingDays.Any(x => x is < 0 or > 6)
            || WorkingDays.Distinct().Count() != WorkingDays.Length)
            throw new DomainException("每週工作日至少勾選一天，且不可重複。");
        if (DateOverrides is null || DateOverrides.Length > 1000 || DateOverrides.Any(x => x is null)
            || DateOverrides.Select(x => x.Date).Distinct().Count() != DateOverrides.Length)
            throw new DomainException("例外日期不可重複，最多 1,000 筆。");
        if (DateOverrides.Any(x => string.IsNullOrWhiteSpace(x.Reason) || x.Reason.Trim().Length > 100))
            throw new DomainException("每個例外日期須填寫 100 字元以內的說明。");
        return this with { WorkingDays = WorkingDays.Order().ToArray(), DateOverrides = DateOverrides.OrderBy(x => x.Date)
            .Select(x => x with { Reason = x.Reason.Trim() }).ToArray() };
    }

    public string ToJson() => JsonSerializer.Serialize(Validated());
    public static ApprovalTimingPolicy FromJson(string? json) => string.IsNullOrWhiteSpace(json)
        ? Default : (JsonSerializer.Deserialize<ApprovalTimingPolicy>(json)
            ?? throw new DomainException("簽核期限快照不完整，請聯絡管理員確認。")).Validated();
}
