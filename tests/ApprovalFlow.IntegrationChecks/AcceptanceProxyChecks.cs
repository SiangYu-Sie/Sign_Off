using System.Net.Http.Json;
using System.Text.Json;
using ApprovalFlow.Application.Routing;
using ApprovalFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.IntegrationChecks;

internal sealed partial class AcceptanceChecks
{
    private async Task ProxiesAsync()
    {
        var start = assertions;
        using var admin = Client(adminId, true);
        var applicant = await Person("AC-D08-A"); var first = await Person("AC-D08-M"); var second = await Person("AC-D08-N");
        var proxy = await Person("AC-D08-P"); var secondProxy = await Person("AC-D08-Q"); var third = await Person("AC-D08-T");
        using var user = Client(applicant.Id); using var originalClient = Client(first.Id); using var proxyClient = Client(proxy.Id);
        const string endpoint = "/api/admin/scheduled-proxies";
        var today = ScheduledProxyRules.TaipeiDate(DateTime.UtcNow);
        object Body(Guid principal, Guid recipient, DateOnly? from = null, DateOnly? to = null) => new
        { principalId = principal, proxyId = recipient, startDate = from ?? today.AddDays(-1), endDate = to ?? today.AddDays(1), reason = "期間代理驗收" };
        Task<JsonElement> Create(Guid principal, Guid recipient, int expected = 201, DateOnly? from = null, DateOnly? to = null) =>
            Send(admin, HttpMethod.Post, endpoint, Body(principal, recipient, from, to), expected: expected);
        Task<JsonElement> Cancel(JsonElement setting, int expected = 204, string? version = null) => Send(admin, HttpMethod.Post,
            $"{endpoint}/{Id(setting)}/cancel", new { reason = "期間代理結束" }, version ?? Version(setting), expected);
        await Send(user, HttpMethod.Get, endpoint, expected: 403);
        await Send(user, HttpMethod.Post, endpoint, Body(first.Id, proxy.Id), expected: 403);
        await Create(first.Id, first.Id, 422);
        await Create(first.Id, proxy.Id, 422, today, today.AddDays(-1));
        var form = await CreateForm(admin, "AC-PROXIES");
        var flow = await CreateWorkflow(admin, "AC-PROXIES", "AC-PROXIES", [Step("原第一關", first.Id), Step("原第二關", second.Id)]);
        await Bind(admin, Id(form), Id(flow));
        async Task<Guid> Submit()
        {
            var draft = await Draft(user, Id(form), Id(flow));
            await Send(user, HttpMethod.Post, $"/api/requests/{Id(draft)}/submit", version: Version(draft));
            return Id(draft);
        }
        var alreadyActive = await Submit();
        var initial = await Pending(alreadyActive);
        fault.EventType = "ScheduledApprovalProxy.Created";
        await Create(first.Id, proxy.Id, 500);
        Check(!await db.ScheduledApprovalProxies.AnyAsync(x => x.PrincipalId == first.Id), "D08 failed creation rolls back schedule and audit");
        var firstSetting = await Create(first.Id, proxy.Id);
        var secondSetting = await Create(second.Id, secondProxy.Id);
        var chain = await Create(proxy.Id, third.Id);
        await Create(first.Id, third.Id, 422);
        await Create(third.Id, first.Id, 422);
        Check((await Pending(alreadyActive)).AssigneeId == first.Id && (await Pending(alreadyActive)).DueAtUtc == initial.DueAtUtc,
            "D08 creating a schedule never transfers an existing pending task");
        await Send(proxyClient, HttpMethod.Get, $"/api/requests/{alreadyActive}/timeline", expected: 403);
        var requestId = await Submit(); var active = await Pending(requestId);
        Check(active.AssigneeId == proxy.Id && active.ScheduledProxyOriginalUserId == first.Id && active.ScheduledProxyDecision == "Applied",
            "D08 first activation applies only one proxy layer and preserves original identity");
        Check(await db.EmailNotifications.AnyAsync(x => x.RequestId == requestId && x.TemplateKey == "ApprovalRequested" && x.RecipientUserId == proxy.Id),
            "D08 initial notification follows actual proxy assignment");
        var waiting = await db.ApprovalTasks.AsNoTracking().SingleAsync(x => x.WorkflowInstance.RequestId == requestId && x.Sequence == 2);
        Check(waiting.AssigneeId == second.Id && waiting.ScheduledProxySettingId is null, "D08 waiting stages are not pre-assigned to scheduled proxies");
        var timeline = await Get(originalClient, $"/api/requests/{requestId}/timeline");
        Check(timeline.GetProperty("rounds")[0].GetProperty("tasks")[0].GetProperty("scheduledProxyOriginalUserName").GetString() == first.DisplayName,
            "D08 original signer retains read access and timeline discloses original principal");
        await Send(originalClient, HttpMethod.Post, $"/api/tasks/{active.Id}/approve", new { }, Convert.ToBase64String(active.RowVersion), 403, Guid.NewGuid().ToString("N"));
        await Act(requestId, "return");
        await Send(admin, HttpMethod.Post, $"{endpoint}/{Id(firstSetting)}/cancel", new { reason = "test" }, expected: 428);
        fault.EventType = "ScheduledApprovalProxy.Cancelled";
        await Cancel(firstSetting, 500);
        Check((await db.ScheduledApprovalProxies.AsNoTracking().SingleAsync(x => x.Id == Id(firstSetting))).CancelledAtUtc is null,
            "D08 cancellation failure rolls back settings and history");
        await Cancel(firstSetting); await Cancel(firstSetting, 409);
        await Send(user, HttpMethod.Post, $"/api/requests/{requestId}/submit", version: await RequestVersion(requestId));
        var resumed = await Pending(requestId);
        Check(resumed.AssigneeId == first.Id && resumed.ResubmittedFromTaskId == active.Id,
            "D08 resubmission returns to original role and re-evaluates current proxy schedule");
        await Act(requestId, "approve");
        var next = await Pending(requestId);
        Check(next.AssigneeId == secondProxy.Id && next.ScheduledProxyOriginalUserId == second.Id && next.ActivatedAtUtc != null,
            "D08 later stage resolves its current scheduled proxy at activation");
        await Cancel(secondSetting);
        Check((await Pending(requestId)).AssigneeId == secondProxy.Id && (await Pending(requestId)).DueAtUtc == next.DueAtUtc,
            "D08 cancellation preserves already delivered proxy task and deadline");
        await Act(requestId, "approve");
        var applicantSetting = await Create(first.Id, applicant.Id);
        var skipApplicant = await Submit();
        Check((await Pending(skipApplicant)).AssigneeId == first.Id && (await Pending(skipApplicant)).ScheduledProxyDecision == "ApplicantSkipped",
            "D08 applicant proxy cannot approve own request and original signer is retained");
        await Cancel(applicantSetting);
        var unavailable = await Create(first.Id, proxy.Id);
        var changing = await db.Users.SingleAsync(x => x.Id == proxy.Id); changing.Deactivate(); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var skipInactive = await Submit();
        Check((await Pending(skipInactive)).AssigneeId == first.Id && (await Pending(skipInactive)).ScheduledProxyDecision == "UnavailableSkipped",
            "D08 proxy becoming inactive before activation is skipped safely");
        await Cancel(unavailable);
        changing = await db.Users.SingleAsync(x => x.Id == proxy.Id); changing.Activate(); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var future = await Create(first.Id, proxy.Id, from: today.AddDays(5), to: today.AddDays(7));
        var futureRequest = await Submit();
        Check((await Pending(futureRequest)).AssigneeId == first.Id && (await Pending(futureRequest)).ScheduledProxySettingId is null,
            "D08 future schedules do not apply early");
        var ra = await Person("AC-D08-R1"); var rb = await Person("AC-D08-R2");
        var responses = await Task.WhenAll(admin.PostAsJsonAsync(endpoint, Body(ra.Id, rb.Id)), admin.PostAsJsonAsync(endpoint, Body(rb.Id, ra.Id)));
        try { Check(responses.Select(x => (int)x.StatusCode).Order().SequenceEqual(new[] { 201, 422 }), "D08 concurrent reverse schedules cannot create a cycle"); }
        finally { foreach (var response in responses) response.Dispose(); }
        Check(await db.AuditLogs.AnyAsync(x => x.EventType == "ApprovalTask.ScheduledProxyEvaluated"), "D08 applied and skipped proxy decisions leave audit history");
        Console.WriteLine($"PASS acceptance: D08 scheduled proxies, access, activation, resubmission, skips, rollback and concurrent cycles: {assertions - start} assertions.");
    }
}
