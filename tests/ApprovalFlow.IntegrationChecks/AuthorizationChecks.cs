using System.Net.Http.Json;
using System.Text.Json;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.IntegrationChecks;

internal static class AuthorizationChecks
{
    public static async Task RunAsync(HttpClient client, ApprovalFlowDbContext db,
        Guid ownerId, Guid reviewerId, Guid administratorId, Guid departmentId)
    {
        var now = DateTime.UtcNow;
        UserProfile Person(string number, bool configured = true)
        {
            var user = UserProfile.CreateUnpaired(number, $"{number}@example.com", number, departmentId, null, null, false);
            user.Activate();
            if (configured) user.SetLocalPasswordHash("test-only-authentication");
            db.Users.Add(user); return user;
        }
        var outsider = Person("AUTH-OTHER");
        var disabled = Person("AUTH-DISABLED"); disabled.Deactivate();
        var firstLogin = Person("AUTH-FIRST", false);
        var pending = Person("AUTH-REVIEW");
        pending.UpdatePersonnel(pending.EmployeeNumber!, pending.Email, pending.DisplayName, departmentId, null, null, true);
        await db.SaveChangesAsync();
        var form = await db.FormDefinitions.AsNoTracking().SingleAsync(x => x.Code == "CHECK-FIELDS");
        var formVersion = await db.FormVersions.AsNoTracking().SingleAsync(x => x.FormDefinitionId == form.Id);

        async Task<HttpResponseMessage> Send(Guid actorId, HttpMethod method, string path, object? body = null,
            byte[]? version = null, bool adminRole = false)
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.Add("X-Test-UserId", actorId.ToString());
            request.Headers.Add("X-Test-Role", adminRole ? "admin" : "user");
            if (body is not null) request.Content = JsonContent.Create(body);
            if (version is not null) request.Headers.TryAddWithoutValidation("If-Match", $"\"{Convert.ToBase64String(version)}\"");
            if (path.StartsWith("/api/tasks/") && method == HttpMethod.Post)
                request.Headers.Add("Idempotency-Key", $"auth-{Guid.NewGuid():N}");
            return await client.SendAsync(request);
        }
        async Task Expect(Guid actor, HttpMethod method, string path, int status, object? body = null,
            byte[]? version = null, bool adminRole = false)
        {
            using var response = await Send(actor, method, path, body, version, adminRole);
            Check((int)response.StatusCode == status, $"{method} {path} expected {status}, got {(int)response.StatusCode}");
        }

        foreach (var type in new[] { "leave", "purchase", "dynamic" })
        {
            var path = $"/api/{type}-requests/";
            object body = type == "dynamic" ? new { formDefinitionId = form.Id, values = new { } } : new { };
            using var create = await Send(ownerId, HttpMethod.Post, path, body);
            Check((int)create.StatusCode == 201, "Applicant can create draft");
            var response = await create.Content.ReadFromJsonAsync<JsonElement>();
            var id = response.GetProperty("id").GetGuid();
            var version = Convert.FromBase64String(response.GetProperty("rowVersion").GetString()!);
            var resource = path + id;
            await Expect(ownerId, HttpMethod.Get, resource, 200);
            await Expect(administratorId, HttpMethod.Get, resource, 200, adminRole: true);
            foreach (var actor in new[] { reviewerId, outsider.Id })
            {
                await Expect(actor, HttpMethod.Get, resource, 403);
                await Expect(actor, HttpMethod.Put, resource, 403, body, version);
                await Expect(actor, HttpMethod.Post, $"/api/requests/{id}/submit", 403, version: version);
            }
            await Expect(outsider.Id, HttpMethod.Get, resource, 403, adminRole: true);
            await Expect(outsider.Id, HttpMethod.Get, $"/api/requests/{id}/timeline", 403, adminRole: true);
            await Expect(administratorId, HttpMethod.Put, resource, 403, body, version, true);
            await Expect(administratorId, HttpMethod.Post, $"/api/requests/{id}/submit", 403, version: version, adminRole: true);
            foreach (var actor in new[] { disabled.Id, pending.Id, firstLogin.Id })
            {
                await Expect(actor, HttpMethod.Post, path, 403, body);
                await Expect(actor, HttpMethod.Get, resource, 403);
                await Expect(actor, HttpMethod.Put, resource, 403, body, version);
                await Expect(actor, HttpMethod.Post, $"/api/requests/{id}/submit", 403, version: version);
            }
            await Expect(ownerId, HttpMethod.Put, resource, 200, body, version);
            db.ChangeTracker.Clear();
            var request = await db.FormRequests.SingleAsync(x => x.Id == id);
            request.Submit(now); await db.SaveChangesAsync();
            await Expect(ownerId, HttpMethod.Put, resource, 409, body, request.RowVersion);
            await Expect(ownerId, HttpMethod.Post, $"/api/requests/{id}/submit", 409, version: request.RowVersion);
            request.MarkReturned(now); await db.SaveChangesAsync();
            await Expect(ownerId, HttpMethod.Put, resource, 200, body, request.RowVersion);
            await db.Entry(request).ReloadAsync();
            request.Submit(now); request.MarkApproved(now); await db.SaveChangesAsync();
            await Expect(ownerId, HttpMethod.Put, resource, 409, body, request.RowVersion);
            await Expect(ownerId, HttpMethod.Post, $"/api/requests/{id}/submit", 409, version: request.RowVersion);
            Check(!await db.ApprovalActions.AnyAsync(x => x.ApprovalTask.WorkflowInstance.RequestId == id),
                "Rejected draft operations create no approval actions");
        }

        var definition = new WorkflowDefinition("CHECK-AUTH", "權限檢查", "Leave", null, false, false, now);
        var workflowVersion = new WorkflowVersion(definition.Id, 1, now);
        db.WorkflowDefinitions.Add(definition); db.WorkflowVersions.Add(workflowVersion); await db.SaveChangesAsync();
        async Task<ApprovalTask> Seed(string state = "normal", Guid? nextAssignee = null)
        {
            var request = new FormRequest($"AUTH-{Guid.NewGuid():N}"[..21], RequestType.Dynamic, ownerId, departmentId, now);
            request.UseFormVersion(form.Id, formVersion.Id);
            if (state != "draft") request.Submit(now);
            if (state == "returned") request.MarkReturned(now);
            if (state == "approved") request.MarkApproved(now);
            if (state == "rejected") request.MarkRejected(now);
            var workflow = new WorkflowInstance(request.Id, definition.Id, workflowVersion.Id, "權限檢查", 1, now);
            if (state is "workflow-returned" or "old-round") workflow.MarkReturned();
            if (state == "old-round") workflow.StartNextRound();
            var task = new ApprovalTask(workflow.Id, state == "self" ? ownerId : reviewerId, 1, now,
                isActive: state != "waiting");
            db.FormRequests.Add(request); db.DynamicFormData.Add(new DynamicFormData(request.Id, "{}"));
            db.WorkflowInstances.Add(workflow); db.ApprovalTasks.Add(task);
            if (nextAssignee is not null) db.ApprovalTasks.Add(new ApprovalTask(workflow.Id, nextAssignee.Value, 2, now, isActive: false));
            await db.SaveChangesAsync(); return task;
        }
        var validTask = await Seed();
        foreach (var action in new[] { "approve", "return", "reject", "delegate" })
        {
            var path = $"/api/tasks/{validTask.Id}/{action}";
            var body = new { comment = "原因", delegateUserId = administratorId };
            foreach (var actor in new[] { ownerId, outsider.Id, disabled.Id, pending.Id, firstLogin.Id })
                await Expect(actor, HttpMethod.Post, path, 403, body, validTask.RowVersion);
            await Expect(administratorId, HttpMethod.Post, path, 403, body, validTask.RowVersion, true);
        }
        await Expect(reviewerId, HttpMethod.Get, $"/api/dynamic-requests/{validTask.WorkflowInstance.RequestId}", 200);
        var invalidTaskIds = new List<Guid>();
        foreach (var state in new[] { "draft", "returned", "approved", "rejected", "workflow-returned", "old-round", "waiting", "self" })
        {
            var task = await Seed(state); invalidTaskIds.Add(task.Id);
            if (state == "draft")
                await Expect(reviewerId, HttpMethod.Get, $"/api/dynamic-requests/{task.WorkflowInstance.RequestId}", 403);
            foreach (var action in new[] { "approve", "return", "reject", "delegate" })
                await Expect(state == "self" ? ownerId : reviewerId, HttpMethod.Post, $"/api/tasks/{task.Id}/{action}",
                    state == "self" ? 403 : 409, new { comment = "原因", delegateUserId = administratorId }, task.RowVersion);
            Check(!await db.ApprovalActions.AnyAsync(x => x.ApprovalTaskId == task.Id), "Invalid state creates no approval action");
        }
        foreach (var next in new[] { disabled.Id, pending.Id, ownerId })
        {
            var task = await Seed(nextAssignee: next);
            await Expect(reviewerId, HttpMethod.Post, $"/api/tasks/{task.Id}/approve", 422, new { comment = "核准" }, task.RowVersion);
            Check(!await db.ApprovalActions.AnyAsync(x => x.ApprovalTaskId == task.Id), "Invalid next approver does not complete current task");
        }
        using var inboxResponse = await Send(reviewerId, HttpMethod.Get, "/api/tasks/inbox?pageSize=100");
        var inbox = await inboxResponse.Content.ReadFromJsonAsync<JsonElement>();
        var ids = inbox.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("taskId").GetGuid()).ToList();
        Check(!ids.Intersect(invalidTaskIds).Any(), "Inbox hides invalid rounds, states and self approvals");
        using var directoryResponse = await Send(reviewerId, HttpMethod.Get, $"/api/users/directory?id={pending.Id}");
        var directory = await directoryResponse.Content.ReadFromJsonAsync<JsonElement>();
        Check(directory.GetArrayLength() == 0, "Pending personnel cannot be selected from directory");

        var pendingFlow = new WorkflowDefinition("AUTH-PENDING", "待確認簽核人", form.Code, null, false, true, now);
        var pendingVersion = new WorkflowVersion(pendingFlow.Id, 1, now);
        pendingVersion.Steps.Add(new WorkflowStep(pendingVersion.Id, 1, "待確認主管", WorkflowAssigneeType.SpecificUser, pending.Id));
        pendingVersion.Publish(now);
        db.WorkflowDefinitions.Add(pendingFlow); db.WorkflowVersions.Add(pendingVersion);
        db.FormWorkflowBindings.Add(new FormWorkflowBinding(formVersion, pendingFlow, false, true));
        await db.SaveChangesAsync();
        using var pendingRouteDraft = await Send(ownerId, HttpMethod.Post, "/api/dynamic-requests/", new
        {
            formDefinitionId = form.Id, workflowDefinitionId = pendingFlow.Id,
            values = new { field0 = "主旨", field1 = "說明", field2 = 1, field3 = "2026-10-21",
                field4 = "2026-10-21T09:30", field5 = false, field6 = "甲" }
        });
        Check(pendingRouteDraft.IsSuccessStatusCode, "Create draft to check pending route");
        var pendingDraft = await pendingRouteDraft.Content.ReadFromJsonAsync<JsonElement>();
        var pendingRequestId = pendingDraft.GetProperty("id").GetGuid();
        await Expect(ownerId, HttpMethod.Post, $"/api/requests/{pendingRequestId}/submit", 422,
            version: Convert.FromBase64String(pendingDraft.GetProperty("rowVersion").GetString()!));
        Check(!await db.WorkflowInstances.AnyAsync(x => x.RequestId == pendingRequestId), "Pending route creates no workflow");

        using var delegateDraftResponse = await Send(ownerId, HttpMethod.Post, "/api/leave-requests/", new
        { leaveType = "Annual", startAt = "2026-10-22T01:00:00Z", endAt = "2026-10-22T02:00:00Z", reason = "測試", delegateUserId = pending.Id });
        Check(delegateDraftResponse.IsSuccessStatusCode, "Create leave draft to check pending work delegate");
        var delegateDraft = await delegateDraftResponse.Content.ReadFromJsonAsync<JsonElement>();
        using var invalidDelegate = await Send(ownerId, HttpMethod.Post, $"/api/requests/{delegateDraft.GetProperty("id").GetGuid()}/submit",
            version: Convert.FromBase64String(delegateDraft.GetProperty("rowVersion").GetString()!));
        Check((int)invalidDelegate.StatusCode == 422, "Pending work delegate blocks submission");
        var delegateError = await invalidDelegate.Content.ReadFromJsonAsync<JsonElement>();
        Check(delegateError.GetProperty("errors").TryGetProperty("delegateUserId", out _), "Work delegate eligibility identified");

        using var anonymous = new HttpClient { BaseAddress = client.BaseAddress };
        Check((int)(await anonymous.GetAsync("/api/tasks/inbox")).StatusCode == 401, "Anonymous user cannot list tasks");
        await Expect(reviewerId, HttpMethod.Post, $"/api/tasks/{validTask.Id}/approve", 200, new { comment = "允許的簽核" }, validTask.RowVersion);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"FAIL: {message}");
    }
}
