using ApprovalFlow.Domain.Scheduling;

namespace ApprovalFlow.Application.Scheduling;

public static class ApprovalDeadlineCalculator
{
    public static DateTime Calculate(DateTime activatedAtUtc, ApprovalTimingPolicy policy)
    {
        policy = policy.Validated();
        var activated = new DateTimeOffset(DateTime.SpecifyKind(activatedAtUtc, DateTimeKind.Utc));
        if (!policy.UseWorkingDays) return activated.UtcDateTime.AddDays(policy.DeadlineDays);
        var local = activated.ToOffset(TimeSpan.FromHours(8));
        var overrides = policy.DateOverrides.ToDictionary(x => x.Date, x => x.IsWorkingDay);
        var days = 0;
        while (days < policy.DeadlineDays)
        {
            local = local.AddDays(1);
            var date = DateOnly.FromDateTime(local.DateTime);
            if (overrides.TryGetValue(date, out var working) ? working : policy.WorkingDays.Contains((int)local.DayOfWeek))
                days++;
        }
        return local.UtcDateTime;
    }
}
