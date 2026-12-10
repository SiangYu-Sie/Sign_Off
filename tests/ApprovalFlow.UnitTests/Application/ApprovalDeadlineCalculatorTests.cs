using ApprovalFlow.Application.Scheduling;
using ApprovalFlow.Domain.Scheduling;
using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;

namespace ApprovalFlow.UnitTests.Application;

public sealed class ApprovalDeadlineCalculatorTests
{
    private static DateTime Utc(string value) => DateTimeOffset.Parse(value).UtcDateTime;
    private static readonly ApprovalTimingPolicy Working = ApprovalTimingPolicy.Default with { UseWorkingDays = true };

    [Theory]
    [InlineData("2026-10-23T09:30:00+08:00", false, "2026-10-26T09:30:00+08:00")]
    [InlineData("2026-10-23T09:30:00+08:00", true, "2026-10-28T09:30:00+08:00")]
    [InlineData("2026-10-24T09:30:00+08:00", true, "2026-10-28T09:30:00+08:00")]
    [InlineData("2026-10-23T23:30:00+08:00", true, "2026-10-28T23:30:00+08:00")]
    public void CountsFromActivationUsingTaipeiCalendar(string activated, bool working, string expected)
    {
        var due = ApprovalDeadlineCalculator.Calculate(Utc(activated), Working with { UseWorkingDays = working });
        Assert.Equal(Utc(expected), due); Assert.Equal(DateTimeKind.Utc, due.Kind);
    }

    [Fact]
    public void HolidayAndMakeupOverrideWeeklyDaysAndPreserveTime()
    {
        var policy = Working with { DateOverrides = [new(new DateOnly(2026, 10, 26), false, "休假"),
            new(new DateOnly(2026, 10, 24), true, "補班")] };
        Assert.Equal(Utc("2026-10-28T09:30:00+08:00"), ApprovalDeadlineCalculator.Calculate(Utc("2026-10-23T09:30:00+08:00"), policy));
        Assert.Equal(Utc("2026-10-29T09:30:00+08:00"), ApprovalDeadlineCalculator.Calculate(Utc("2026-10-23T09:30:00+08:00"),
            policy with { DateOverrides = [new(new DateOnly(2026, 10, 26), false, "休假")] }));
    }

    [Fact]
    public void CalendarModeIgnoresWorkdayOverrides()
    {
        var policy = ApprovalTimingPolicy.Default with { DateOverrides = [new(new DateOnly(2026, 10, 26), false, "休假")] };
        Assert.Equal(Utc("2026-10-26T09:30:00+08:00"), ApprovalDeadlineCalculator.Calculate(Utc("2026-10-23T09:30:00+08:00"), policy));
    }

    [Fact]
    public void RejectsInvalidAndDuplicateConfiguration()
    {
        ApprovalTimingPolicy[] invalid = [Working with { DeadlineDays = 0 }, Working with { DeadlineDays = 366 },
            Working with { WorkingDays = [] }, Working with { WorkingDays = [1, 1] }, Working with { WorkingDays = [7] },
            Working with { ReminderIntervalHours = 0 }, Working with { ReminderIntervalHours = 721 },
            Working with { DateOverrides = [new(new DateOnly(2026, 10, 26), false, "")] },
            Working with { DateOverrides = [new(new DateOnly(2026, 10, 26), false, "a"), new(new DateOnly(2026, 10, 26), true, "b")] }];
        foreach (var policy in invalid) Assert.Throws<DomainException>(() => policy.Validated());
    }

    [Fact]
    public void WaitingTaskHasNoTimerAndActivationSetsBothTimes()
    {
        var created = Utc("2026-10-20T10:00:00Z"); var activated = created.AddDays(6);
        var task = new ApprovalTask(Guid.NewGuid(), Guid.NewGuid(), 2, created, created.AddDays(3), isActive: false);
        Assert.Null(task.ActivatedAtUtc); Assert.Null(task.DueAtUtc);
        task.Activate(activated, activated.AddDays(3));
        Assert.Equal(activated, task.ActivatedAtUtc); Assert.Equal(activated.AddDays(3), task.DueAtUtc);
    }

    [Fact]
    public void DelegationAndHandoffPreserveOriginalTimer()
    {
        var created = Utc("2026-10-20T10:00:00Z"); var user = Guid.NewGuid();
        var task = new ApprovalTask(Guid.NewGuid(), user, 1, created, created.AddDays(3));
        task.Delegate(user, Guid.NewGuid(), null, "test", created.AddDays(1));
        var replacement = task.CreateDelegatedTask(Guid.NewGuid(), created.AddDays(1));
        Assert.Equal(created, replacement.ActivatedAtUtc); Assert.Equal(task.DueAtUtc, replacement.DueAtUtc);
        var handoff = replacement.HandOff(Guid.NewGuid(), Guid.NewGuid(), "測試", created.AddDays(2)).Replacement;
        Assert.Equal(created, handoff.ActivatedAtUtc); Assert.Equal(task.DueAtUtc, handoff.DueAtUtc);
    }

    [Fact]
    public void MissingLegacySnapshotUsesOriginalDefault()
    {
        var policy = ApprovalTimingPolicy.FromJson(null);
        Assert.Equal(3, policy.DeadlineDays); Assert.False(policy.UseWorkingDays);
        var restored = ApprovalTimingPolicy.FromJson(Working.ToJson());
        Assert.True(restored.UseWorkingDays); Assert.Equal(Working.WorkingDays, restored.WorkingDays);
    }
}
