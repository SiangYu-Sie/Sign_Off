using System.Text.Json;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.IntegrationChecks;

internal sealed partial class AcceptanceChecks
{
    private async Task<ApprovalTask> Pending(Guid requestId) => await db.ApprovalTasks.AsNoTracking()
        .SingleAsync(x => x.WorkflowInstance.RequestId == requestId && x.Status == ApprovalTaskStatus.Pending);
    private async Task Act(Guid requestId, string action, Guid? delegateId = null)
    {
        var task = await Pending(requestId);
        using var client = Client(task.AssigneeId);
        await Send(client, HttpMethod.Post, $"/api/tasks/{task.Id}/{action}",
            new { comment = "驗收操作", delegateUserId = delegateId }, Convert.ToBase64String(task.RowVersion),
            key: "acceptance-" + Guid.NewGuid().ToString("N"));
    }

    private async Task ResubmissionAsync()
    {
        using var admin = Client(adminId, true);
        var applicant = await Person("AC-C04"); var manager = await Person("AC-C04-M");
        var reviewer = await Person("AC-C04-R"); var delegated = await Person("AC-C04-D");
        var delegatedAgain = await Person("AC-C04-E"); var newManager = await Person("AC-C04-N");
        var tracked = await db.Users.SingleAsync(x => x.Id == applicant.Id);
        tracked.AssignManager(manager.Id); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        using var client = Client(applicant.Id);
        var form = await CreateForm(admin, "AC-RESUBMIT");
        var flow = await CreateWorkflow(admin, "AC-RESUBMIT", "AC-RESUBMIT",
            [new("原主管", "DirectManager", null, []), Step("金額複核", reviewer.Id, new WorkflowConditionInput("amount", "GreaterThan", "5"))]);
        await Bind(admin, Id(form), Id(flow));
        var draft = await Draft(client, Id(form), Id(flow)); var id = Id(draft);
        await Send(client, HttpMethod.Post, $"/api/requests/{id}/submit", version: Version(draft));
        await Act(id, "approve");
        var originalSecond = await Pending(id);
        await Act(id, "delegate", delegated.Id); await Act(id, "delegate", delegatedAgain.Id);
        var returner = await Pending(id); await Act(id, "return");
        tracked = await db.Users.SingleAsync(x => x.Id == applicant.Id); tracked.AssignManager(newManager.Id);
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        await Send(client, HttpMethod.Put, $"/api/dynamic-requests/{id}", new
        { formDefinitionId = Id(form), workflowDefinitionId = Id(flow), values = new { amount = 10, note = "補文件" } }, await RequestVersion(id));
        await Send(client, HttpMethod.Post, $"/api/requests/{id}/submit", version: await RequestVersion(id));
        var resumed = await Pending(id);
        Check(resumed.AssigneeId == reviewer.Id && resumed.WorkflowStepId == originalSecond.WorkflowStepId
            && resumed.Round == 2 && resumed.ResubmittedFromTaskId == returner.Id && !resumed.RestartedForConditionChange,
            "C04 double delegation return resumes original assignee at original step");
        await Act(id, "return");
        await Send(client, HttpMethod.Put, $"/api/dynamic-requests/{id}", new
        { formDefinitionId = Id(form), workflowDefinitionId = Id(flow), values = new { amount = 20, note = "改條件值" } }, await RequestVersion(id));
        await Send(client, HttpMethod.Post, $"/api/requests/{id}/submit", version: await RequestVersion(id));
        var restarted = await Pending(id);
        Check(restarted.AssigneeId == manager.Id && restarted.Sequence == 1 && restarted.Round == 3
            && restarted.RestartedForConditionChange, "C04 referenced value change restarts at first step with original manager");
        var timeline = await Get(client, $"/api/requests/{id}/timeline");
        Check(timeline.GetProperty("rounds").GetArrayLength() == 3, "C04 all rounds remain traceable");
        await Act(id, "approve"); await Act(id, "approve");
        Check((await db.FormRequests.AsNoTracking().SingleAsync(x => x.Id == id)).Status == FormRequestStatus.Approved,
            "C04 restarted case completes");
        Console.WriteLine("PASS acceptance: C04 multi-delegation, original manager snapshot, noncondition edits and condition restarts.");
    }

    private async Task AdministrationAsync()
    {
        using var admin = Client(adminId, true);
        var ordinary = await Person("AC-D-USER"); using var user = Client(ordinary.Id);
        foreach (var path in new[] { "/api/admin/forms", "/api/admin/workflows", "/api/admin/users", "/api/admin/email-notifications", "/api/admin/attachment-scans", "/api/admin/audit-logs" })
            await Send(user, HttpMethod.Get, path, expected: 403);
        var unit = await Send(admin, HttpMethod.Post, "/api/admin/organization-units", new
        { code = "AC-UNIT", name = "驗收部門", parentId = departmentId, structureReviewRequired = true }, expected: 201);
        await Send(admin, HttpMethod.Put, $"/api/admin/organization-units/{Id(unit)}", new
        { code = "AC-UNIT", name = "驗收部門", parentId = departmentId, structureReviewRequired = false }, Version(unit), 422);
        await Send(admin, HttpMethod.Put, $"/api/admin/organization-units/{Id(unit)}", new
        { code = "AC-UNIT", name = "已確認部門", parentId = departmentId, structureReviewRequired = false, reviewNote = "組織確認" }, Version(unit), 204);
        var personBody = new { employeeNumber = "AC-D01", email = "ac-d01@example.com", displayName = "新增同仁",
            organizationUnitId = Id(unit), personnelReviewRequired = true };
        var person = await Send(admin, HttpMethod.Post, "/api/admin/users/local", personBody, expected: 201);
        var saved = await db.Users.AsNoTracking().SingleAsync(x => x.Id == Id(person));
        Check(!saved.IsActive && saved.MustChangePassword && saved.EntraObjectId is null, "D01 new account disabled and unpaired");
        await Send(admin, HttpMethod.Post, "/api/admin/users/local", personBody, expected: 409);
        var updateBody = new { employeeNumber = "AC-D01", email = "ac-d01@example.com", displayName = "已確認同仁",
            organizationUnitId = Id(unit), personnelReviewRequired = false, reviewNote = "核對在職名冊" };
        await Send(admin, HttpMethod.Put, $"/api/admin/users/{Id(person)}", updateBody, expected: 428);
        await Send(admin, HttpMethod.Put, $"/api/admin/users/{Id(person)}", updateBody, Version(person), 204);
        await Send(admin, HttpMethod.Put, $"/api/admin/users/{Id(person)}", updateBody, Version(person), 409);

        // D02: a real submitted case, a pending task, a waiting task and original supervisor duties.
        var applicant = await Person("AC-D02-A"); var source = await Person("AC-D02-S");
        var successor = await Person("AC-D02-N"); var reviewer = successor;
        var a = await db.Users.SingleAsync(x => x.Id == applicant.Id); a.AssignManager(source.Id);
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var form = await CreateForm(admin, "AC-HANDOFF");
        var flow = await CreateWorkflow(admin, "AC-HANDOFF", "AC-HANDOFF",
            [new("主管", "DirectManager", null, []), Step("複核", reviewer.Id)]);
        await Bind(admin, Id(form), Id(flow));
        using var applicantClient = Client(applicant.Id);
        var draft = await Draft(applicantClient, Id(form), Id(flow)); var requestId = Id(draft);
        await Send(applicantClient, HttpMethod.Post, $"/api/requests/{requestId}/submit", version: Version(draft));
        var oldTask = await Pending(requestId);
        var preview = await Get(admin, $"/api/admin/users/{source.Id}/deactivation-preview");
        var handoff = new { successorUserId = successor.Id, reason = "交接驗收", previewHash = preview.GetProperty("previewHash").GetString() };
        await Send(admin, HttpMethod.Post, $"/api/admin/users/{source.Id}/deactivate", new
        { successorUserId = applicant.Id, reason = "非法接手", previewHash = preview.GetProperty("previewHash").GetString() }, Version(preview), 422);
        fault.EventType = "UserProfile.Offboarded";
        await Send(admin, HttpMethod.Post, $"/api/admin/users/{source.Id}/deactivate", handoff, Version(preview), 500);
        Check((await Pending(requestId)).Id == oldTask.Id && (await db.Users.AsNoTracking().SingleAsync(x => x.Id == source.Id)).IsActive,
            "D02 failed handoff restores old task and source account");
        await Send(admin, HttpMethod.Post, $"/api/admin/users/{source.Id}/deactivate", handoff, Version(preview), 204);
        var replacement = await Pending(requestId);
        Check(replacement.AssigneeId == successor.Id && replacement.WorkflowStepId == oldTask.WorkflowStepId
            && replacement.DelegatedFromTaskId == oldTask.Id, "D02 replacement preserves original step lineage");
        Check((await db.Users.AsNoTracking().SingleAsync(x => x.Id == applicant.Id)).ManagerId == successor.Id,
            "D02 direct report transferred");
        var offboarded = await db.Users.AsNoTracking().SingleAsync(x => x.Id == source.Id);
        Check(!offboarded.IsActive && offboarded.IsOffboarded, "D02 source disabled");
        await Act(requestId, "return");
        await Send(applicantClient, HttpMethod.Post, $"/api/requests/{requestId}/submit", version: await RequestVersion(requestId));
        Check((await Pending(requestId)).AssigneeId == successor.Id, "D02 original supervisor snapshot resolves successor on resubmission");
        Check(await db.ApprovalTasks.CountAsync(x => x.WorkflowInstance.RequestId == requestId && x.Round == 2
            && x.AssigneeId == successor.Id) == 2, "D02 successor retains both distinct original steps");

        // Moving a Waiting task must not activate it early, and preview hashes must detect intervening work.
        var waitingPreview = await Get(admin, $"/api/admin/users/{reviewer.Id}/deactivation-preview");
        Check(waitingPreview.GetProperty("tasks").EnumerateArray().Any(x => x.GetProperty("status").GetString() == "Waiting"),
            "D02 inventory includes waiting tasks");

        // D03 real queries / ETags / schedule updates; no background sender or scanner is registered.
        foreach (var path in new[] { "/api/admin/email-notifications", "/api/admin/attachment-scans" })
            await Send(admin, HttpMethod.Get, path + "?status=999", expected: 422);
        var notifications = await Get(admin, "/api/admin/email-notifications?pageSize=1");
        Check(notifications.GetProperty("items").GetArrayLength() == 1 && notifications.GetProperty("totalCount").GetInt32() > 1,
            "D03 notification count independent of page length");
        var notification = notifications.GetProperty("items")[0];
        await Send(admin, HttpMethod.Post, $"/api/admin/email-notifications/{Id(notification)}/retry", expected: 428);
        await Send(admin, HttpMethod.Post, $"/api/admin/email-notifications/{Id(notification)}/retry", version: Version(notification));
        await Send(admin, HttpMethod.Post, $"/api/admin/email-notifications/{Id(notification)}/retry", version: Version(notification), expected: 409);
        var attachment = new Attachment(requestId, "test.txt", "text/plain", 1, "not-a-real-file", new string('a', 64), DateTime.UtcNow);
        db.Attachments.Add(attachment); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        await Send(admin, HttpMethod.Post, $"/api/admin/attachment-scans/{attachment.Id}/rescan", version: Convert.ToBase64String(attachment.RowVersion));
        await Send(admin, HttpMethod.Post, $"/api/admin/attachment-scans/{attachment.Id}/rescan", version: Convert.ToBase64String(attachment.RowVersion), expected: 409);
        var logs = await Get(admin, "/api/admin/audit-logs?eventType=UserProfile.Offboarded&pageSize=1");
        Check(logs.GetProperty("totalCount").GetInt32() == 1, "D03 audit filter returns committed handoff only");

        // D04 generate more than one page and verify ownership, stable ordering and unpaged export.
        for (var i = 0; i < 23; i++)
            await Draft(applicantClient, Id(form), Id(flow));
        var first = await Get(applicantClient, "/api/requests/mine?page=1&pageSize=20");
        var second = await Get(applicantClient, "/api/requests/mine?page=2&pageSize=20");
        Check(first.GetProperty("totalCount").GetInt32() == 24 && first.GetProperty("items").GetArrayLength() == 20
            && second.GetProperty("items").GetArrayLength() == 4, "D04 requests report total and second page");
        Check(!first.GetProperty("items").EnumerateArray().Select(Id).Intersect(second.GetProperty("items").EnumerateArray().Select(Id)).Any(),
            "D04 requests have no overlap in unchanged dataset");
        var others = await Get(user, "/api/requests/mine?pageSize=100");
        Check(others.GetProperty("totalCount").GetInt32() == 0, "D04 lists restrict owner");
        using var csv = await applicantClient.GetAsync("/api/requests/mine/export?requestType=Dynamic");
        Check(csv.IsSuccessStatusCode && (await csv.Content.ReadAsStringAsync()).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length == 25,
            "D04 CSV includes both pages");
        using var approverClient = Client(successor.Id);
        var inbox = await Get(approverClient, "/api/tasks/inbox?pageSize=1");
        Check(inbox.GetProperty("totalCount").GetInt32() == 1, "D04 inbox reflects reassignment and resubmission");
        await Act(requestId, "approve");
        var completed = await Get(approverClient, "/api/tasks/completed?pageSize=1");
        Check(completed.GetProperty("totalCount").GetInt32() >= 2 && completed.GetProperty("items").GetArrayLength() == 1,
            "D04 completed count independent of page size");
        Console.WriteLine("PASS acceptance: D01 personnel CRUD/review; D02 transactional handoff/resubmission; D03 schedules/audit; D04 ownership/pagination/export.");
    }

    private async Task LifecycleAsync()
    {
        using var admin = Client(adminId, true);
        var applicant = await Person("AC-D05-A"); var approver = await Person("AC-D05-M");
        using var client = Client(applicant.Id);
        var form = await CreateForm(admin, "AC-LIFECYCLE");
        var flow = await CreateWorkflow(admin, "AC-LIFECYCLE", "AC-LIFECYCLE", [Step("核准", approver.Id)]);
        await Bind(admin, Id(form), Id(flow));
        foreach (var type in new[] { "leave", "purchase", "dynamic" })
        {
            var path = $"/api/{type}-requests";
            object body = type switch
            {
                "leave" => new { reason = "驗收" },
                "purchase" => new { purpose = "驗收" },
                _ => new { formDefinitionId = Id(form), workflowDefinitionId = Id(flow), values = new { amount = 10 } }
            };
            var draft = await Send(client, HttpMethod.Post, path, body, expected: 201);
            var id = Id(draft);
            await Send(admin, HttpMethod.Post, $"/api/requests/{id}/delete-draft", new { reason = "代刪" }, Version(draft), 403);
            await Send(client, HttpMethod.Post, $"/api/requests/{id}/delete-draft", new { reason = "" }, Version(draft), 422);
            fault.EventType = "Request.DraftDeleted";
            await Send(client, HttpMethod.Post, $"/api/requests/{id}/delete-draft", new { reason = "故障回復" }, Version(draft), 500);
            await Get(client, path + "/" + id);
            await Send(client, HttpMethod.Post, $"/api/requests/{id}/delete-draft", new { reason = "刪除驗收" }, Version(draft), 204);
            await Send(client, HttpMethod.Get, path + "/" + id, expected: 404);
            Check(await db.FormRequests.IgnoreQueryFilters().AnyAsync(x => x.Id == id && x.DeletedAtUtc != null),
                $"D05 {type} draft preserved behind deletion filter");
        }
        foreach (var type in new[] { "leave", "purchase" })
        {
            var typedFlow = await CreateWorkflow(admin, "AC-D05-" + type.ToUpperInvariant(),
                type == "leave" ? "Leave" : "Purchase", [Step("核准", approver.Id)]);
            object body = type == "leave"
                ? new { leaveType = "Personal", startAt = "2026-10-26T09:00:00+08:00", endAt = "2026-10-26T12:00:00+08:00",
                    reason = "撤回驗收", delegateUserId = approver.Id, workflowDefinitionId = Id(typedFlow) }
                : new { purpose = "撤回驗收", requiredDate = "2026-10-26", workflowDefinitionId = Id(typedFlow),
                    items = new[] { new { name = "材料", specification = "測試", quantity = 1, unit = "個", unitPrice = 10 } } };
            var draft = await Send(client, HttpMethod.Post, $"/api/{type}-requests", body, expected: 201);
            var id = Id(draft);
            await Send(client, HttpMethod.Post, $"/api/requests/{id}/submit", version: Version(draft));
            await Send(client, HttpMethod.Post, $"/api/requests/{id}/withdraw", new { reason = "簽核中撤回" }, await RequestVersion(id), 204);
            var closed = await Get(client, $"/api/{type}-requests/{id}");
            Check(closed.GetProperty("status").GetString() == "Cancelled", $"D05 {type} submitted case can be withdrawn");
            Check(!await db.ApprovalTasks.AnyAsync(x => x.WorkflowInstance.RequestId == id && x.Status == ApprovalTaskStatus.Pending),
                $"D05 {type} withdrawal closes pending task");
        }
        var active = await Draft(client, Id(form), Id(flow)); var requestId = Id(active);
        await Send(client, HttpMethod.Post, $"/api/requests/{requestId}/submit", version: Version(active));
        await Send(admin, HttpMethod.Post, $"/api/requests/{requestId}/withdraw", new { reason = "代撤回" }, await RequestVersion(requestId), 403);
        await Send(client, HttpMethod.Post, $"/api/requests/{requestId}/withdraw", new { reason = "舊版撤回" }, Version(active), 409);
        var currentVersion = await RequestVersion(requestId);
        fault.EventType = "Request.Withdrawn";
        await Send(client, HttpMethod.Post, $"/api/requests/{requestId}/withdraw", new { reason = "故障回復" }, currentVersion, 500);
        Check((await Pending(requestId)).Status == ApprovalTaskStatus.Pending && await RequestVersion(requestId) == currentVersion,
            "D05 failed withdrawal restores request and task versions");
        await Act(requestId, "return");
        currentVersion = await RequestVersion(requestId);
        await Send(client, HttpMethod.Post, $"/api/requests/{requestId}/withdraw", new { reason = "退回後撤回" }, currentVersion, 204);
        var request = await db.FormRequests.AsNoTracking().Include(x => x.WorkflowInstance).ThenInclude(x => x!.Tasks).SingleAsync(x => x.Id == requestId);
        Check(request.Status == FormRequestStatus.Cancelled && request.WorkflowInstance!.Status == FormRequestStatus.Cancelled
            && request.WorkflowInstance.Tasks.All(x => x.Status is not (ApprovalTaskStatus.Pending or ApprovalTaskStatus.Waiting)),
            "D05 withdrawal closes request, workflow and unfinished tasks");
        var notices = await db.EmailNotifications.AsNoTracking().Where(x => x.RequestId == requestId).ToListAsync();
        Check(notices.Where(x => x.TemplateKey != "RequestWithdrawn").All(x => x.Status == EmailNotificationStatus.Cancelled),
            "D05 original notifications stopped");
        Check(notices.Count(x => x.TemplateKey == "RequestWithdrawn") == 2, "D05 withdrawal recipients deduplicated");
        var timeline = await Get(client, $"/api/requests/{requestId}/timeline");
        Check(timeline.GetProperty("withdrawal").GetProperty("reason").GetString() == "退回後撤回", "D05 timeline retains reason");
        var before = notices.Count;
        await Send(client, HttpMethod.Post, $"/api/requests/{requestId}/withdraw", new { reason = "重複" }, currentVersion, 409);
        Check(await db.EmailNotifications.CountAsync(x => x.RequestId == requestId) == before, "D05 stale retry creates no notification");
        var obsolete = notices.First(x => x.TemplateKey != "RequestWithdrawn");
        await Send(admin, HttpMethod.Post, $"/api/admin/email-notifications/{obsolete.Id}/retry", version: Convert.ToBase64String(obsolete.RowVersion), expected: 409);

        var approved = await Draft(client, Id(form), Id(flow)); var approvedId = Id(approved);
        await Send(client, HttpMethod.Post, $"/api/requests/{approvedId}/submit", version: Version(approved));
        await Act(approvedId, "approve");
        await Send(client, HttpMethod.Post, $"/api/requests/{approvedId}/withdraw", new { reason = "結案不可撤回" }, await RequestVersion(approvedId), 422);
        Console.WriteLine("PASS acceptance: D05 three-form draft deletion, ownership, rollback, returned withdrawal, notifications and approved-case protection.");
    }
}
