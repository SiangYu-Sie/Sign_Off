using ApprovalFlow.Application.Scheduling;
using ApprovalFlow.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.IntegrationChecks;

internal sealed partial class AcceptanceChecks
{
    private async Task TimingAsync()
    {
        var initialAssertions = assertions;
        using var admin = Client(adminId, true);
        var applicant = await Person("AC-D06-A"); var first = await Person("AC-D06-M"); var second = await Person("AC-D06-N");
        using var client = Client(applicant.Id);
        const string endpoint = "/api/admin/approval-timing";
        await Send(client, HttpMethod.Get, endpoint, expected: 403);
        await Send(client, HttpMethod.Put, endpoint, new { }, expected: 403);
        var original = await Get(admin, endpoint);
        Check(original.GetProperty("deadlineDays").GetInt32() == 3 && !original.GetProperty("useWorkingDays").GetBoolean(), "D06 defaults retain three calendar days");
        object Policy(int days = 3, bool working = true, bool enabled = false, int interval = 24) => new
        {
            deadlineDays = days, useWorkingDays = working, workingDays = new[] { 1, 2, 3, 4, 5 },
            dateOverrides = new[] { new { date = "2026-10-26", isWorkingDay = false, reason = "公司休假" }, new { date = "2026-10-24", isWorkingDay = true, reason = "補班" } },
            remindersEnabled = enabled, reminderIntervalHours = interval, changeReason = "期限測試"
        };
        await Send(admin, HttpMethod.Put, endpoint, Policy(), expected: 428);
        await Send(admin, HttpMethod.Put, endpoint, Policy(), "bad", 422);
        await Send(admin, HttpMethod.Put, endpoint, Policy(days: 0), Version(original), 422);
        await Send(admin, HttpMethod.Put, endpoint, Policy(interval: 0), Version(original), 422);
        await Send(admin, HttpMethod.Put, endpoint, new { deadlineDays = 3, workingDays = new[] { 1 },
            dateOverrides = Array.Empty<object>(), remindersEnabled = false, escalationsEnabled = true,
            reminderIntervalHours = 24, changeReason = "升級需催簽" }, Version(original), 422);
        await Send(admin, HttpMethod.Put, endpoint, new { deadlineDays = 3, workingDays = new[] { 1 },
            dateOverrides = Array.Empty<object>(), reminderIntervalHours = 24, changeReason = "" }, Version(original), 422);
        var auditBefore = await db.AuditLogs.CountAsync(x => x.EventType == "ApprovalTimingSettings.Updated");
        fault.EventType = "ApprovalTimingSettings.Updated";
        await Send(admin, HttpMethod.Put, endpoint, Policy(), Version(original), 500);
        Check(Version(await Get(admin, endpoint)) == Version(original)
            && await db.AuditLogs.CountAsync(x => x.EventType == "ApprovalTimingSettings.Updated") == auditBefore,
            "D06 failed settings save rolls back row and audit");
        var settings = await Send(admin, HttpMethod.Put, endpoint, Policy(), Version(original));
        await Send(admin, HttpMethod.Put, endpoint, Policy(), Version(original), 409);
        Check(settings.GetProperty("timeZone").GetString() == "Asia/Taipei"
            && settings.GetProperty("automaticRemindersAvailable").GetBoolean()
            && !settings.GetProperty("emailDeliveryEnabled").GetBoolean(), "D06 timezone, reminder availability and disabled delivery explicit");

        var form = await CreateForm(admin, "AC-DEADLINES");
        var flow = await CreateWorkflow(admin, "AC-DEADLINES", "AC-DEADLINES", [Step("第一關", first.Id), Step("第二關", second.Id)]);
        await Bind(admin, Id(form), Id(flow));
        var draft = await Draft(client, Id(form), Id(flow)); var id = Id(draft);
        await Send(client, HttpMethod.Post, $"/api/requests/{id}/submit", version: Version(draft));
        var instance = await db.WorkflowInstances.AsNoTracking().SingleAsync(x => x.RequestId == id);
        var policy = ApprovalTimingPolicy.FromJson(instance.DeadlinePolicyJson);
        Check(policy.UseWorkingDays && policy.DateOverrides.Length == 2, "D06 first submission captures exact timing policy");
        var pending = await Pending(id);
        Check(pending.ActivatedAtUtc.HasValue && pending.DueAtUtc == ApprovalDeadlineCalculator.Calculate(pending.ActivatedAtUtc.Value, policy),
            "D06 first stage deadline starts at activation");
        var waiting = await db.ApprovalTasks.SingleAsync(x => x.WorkflowInstanceId == instance.Id && x.Sequence == 2);
        Check(waiting.ActivatedAtUtc is null && waiting.DueAtUtc is null, "D06 waiting stage has no premature deadline");
        db.Entry(waiting).Property(x => x.CreatedAtUtc).CurrentValue = DateTime.UtcNow.AddDays(-20);
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        settings = await Send(admin, HttpMethod.Put, endpoint, Policy(days: 7, working: false, enabled: true, interval: 48), Version(settings));
        Check((await Pending(id)).DueAtUtc == pending.DueAtUtc, "D06 settings change does not rewrite active deadline");
        await Act(id, "approve");
        var next = await Pending(id);
        Check(next.ActivatedAtUtc > next.CreatedAtUtc.AddDays(19) && next.DueAtUtc == ApprovalDeadlineCalculator.Calculate(next.ActivatedAtUtc!.Value, policy),
            "D06 delayed second stage starts now using original working-day snapshot");
        var timeline = await Get(client, $"/api/requests/{id}/timeline");
        Check(timeline.GetProperty("rounds")[0].GetProperty("tasks")[1].GetProperty("dueAtUtc").GetString()!.EndsWith('Z'),
            "D06 timeline timestamps include UTC timezone suffix");
        await Act(id, "delegate", first.Id);
        var delegated = await Pending(id);
        Check(delegated.ActivatedAtUtc == next.ActivatedAtUtc && delegated.DueAtUtc == next.DueAtUtc,
            "D06 API delegation preserves original activation and deadline");
        await Act(id, "return");
        await Send(client, HttpMethod.Post, $"/api/requests/{id}/submit", version: await RequestVersion(id));
        var resumed = await Pending(id);
        Check(resumed.AssigneeId == second.Id && resumed.ActivatedAtUtc >= next.ActivatedAtUtc
            && resumed.DueAtUtc == ApprovalDeadlineCalculator.Calculate(resumed.ActivatedAtUtc!.Value, policy),
            "D06 resubmission starts a new timer with original policy");
        var newer = await Draft(client, Id(form), Id(flow));
        await Send(client, HttpMethod.Post, $"/api/requests/{Id(newer)}/submit", version: Version(newer));
        var newerTask = await Pending(Id(newer));
        Check(newerTask.DueAtUtc == newerTask.ActivatedAtUtc!.Value.AddDays(7), "D06 new cases use newly saved calendar-day settings");
        Check((await db.WorkflowInstances.AsNoTracking().SingleAsync(x => x.RequestId == id)).DeadlinePolicyJson == instance.DeadlinePolicyJson,
            "D06 original snapshot remains immutable through resubmission");
        await Send(admin, HttpMethod.Put, endpoint, new { deadlineDays = 3, useWorkingDays = false,
            workingDays = new[] { 1, 2, 3, 4, 5 }, dateOverrides = Array.Empty<object>(), remindersEnabled = false,
            reminderIntervalHours = 24, changeReason = "還原測試環境預設" }, Version(settings));
        Console.WriteLine($"PASS acceptance: D06 timing settings, activation, snapshots, rollback, delegation and resubmission: {assertions - initialAssertions} assertions.");
    }
}
