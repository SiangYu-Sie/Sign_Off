using System.Net.Http.Json;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.IntegrationChecks;

internal static class IdempotencyChecks
{
    public static async Task RunAsync(HttpClient client, ApprovalFlowDbContext db, ApprovalCommandBarrier barrier,
        Guid applicantId, Guid assigneeId, Guid otherId, Guid departmentId)
    {
        var now = DateTime.UtcNow;
        var definition = new WorkflowDefinition("CHECK-IDEMPOTENCY", "結果回放", "Leave", null, false, false, now);
        var version = new WorkflowVersion(definition.Id, 1, now);
        db.WorkflowDefinitions.Add(definition); db.WorkflowVersions.Add(version);
        await db.SaveChangesAsync();
        async Task<ApprovalTask> Seed(bool next = false)
        {
            var request = new FormRequest($"IDEM-{Guid.NewGuid():N}"[..21], RequestType.Leave, applicantId, departmentId, now);
            request.Submit(now);
            var instance = new WorkflowInstance(request.Id, definition.Id, version.Id, "回放檢查", 1, now);
            var task = new ApprovalTask(instance.Id, assigneeId, 1, now);
            db.FormRequests.Add(request); db.WorkflowInstances.Add(instance); db.ApprovalTasks.Add(task);
            if (next) db.ApprovalTasks.Add(new ApprovalTask(instance.Id, otherId, 2, now, isActive: false));
            await db.SaveChangesAsync();
            return task;
        }
        async Task<HttpResponseMessage> Send(ApprovalTask task, string action, string key, string comment = "原始意見", Guid? target = null, Guid? actor = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/tasks/{task.Id}/{action}")
                { Content = JsonContent.Create(new { comment, delegateUserId = target ?? otherId }) };
            request.Headers.Add("X-Test-UserId", (actor ?? assigneeId).ToString());
            request.Headers.TryAddWithoutValidation("If-Match", $"\"{Convert.ToBase64String(task.RowVersion)}\"");
            request.Headers.Add("Idempotency-Key", key);
            return await client.SendAsync(request);
        }
        async Task<ApprovalCommandResponse> Success(HttpResponseMessage response)
        {
            Check(response.IsSuccessStatusCode, $"Command returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
            return (await response.Content.ReadFromJsonAsync<ApprovalCommandResponse>())!;
        }
        foreach (var action in new[] { "approve", "return", "reject", "delegate" })
        {
            var task = await Seed(action == "approve");
            var key = $"receipt-{action}-{Guid.NewGuid():N}";
            var first = await Success(await Send(task, action, key));
            Check(!first.Replayed, "First execution is not a replay");
            Check((int)(await Send(task, action, key, "變更意見")).StatusCode == 409, "Same key cannot change comment");
            if (action == "delegate")
                Check((int)(await Send(task, action, key, target: applicantId)).StatusCode == 409, "Same key cannot change delegate");
            Check((int)(await Send(task, action == "approve" ? "reject" : "approve", key)).StatusCode == 409,
                "Same key cannot change action");
            if (first.NextTaskId is Guid nextId)
            {
                var nextTask = await db.ApprovalTasks.AsNoTracking().SingleAsync(x => x.Id == nextId);
                await Success(await Send(nextTask, "approve", key, actor: otherId));
            }
            var notificationCount = await db.EmailNotifications.CountAsync();
            var replay = await Success(await Send(task, action, key));
            Check(replay == first with { Replayed = true }, "Replay retains original status, next task and RowVersion after later actions");
            Check(await db.ApprovalActions.CountAsync(x => x.ApprovalTaskId == task.Id) == 1, "Replay creates no duplicate action");
            Check(await db.AuditLogs.CountAsync(x => x.EntityId == task.Id.ToString() && x.EventType.StartsWith("ApprovalTask.")) == 1,
                "Replay creates no duplicate audit");
            Check(await db.EmailNotifications.CountAsync() == notificationCount, "Replay creates no duplicate notification");
            var differentTask = await Seed();
            Check((int)(await Send(differentTask, action, key)).StatusCode == 409, "Same actor cannot reuse key on another task");
            Check(!await db.ApprovalActions.AnyAsync(x => x.ApprovalTaskId == differentTask.Id), "Key conflict does not modify another task");
        }

        foreach (var differentContent in new[] { false, true })
        {
            var task = await Seed();
            var key = $"parallel-{Guid.NewGuid():N}";
            barrier.Arm(key);
            var responses = await Task.WhenAll(Send(task, "delegate", key),
                Send(task, "delegate", key, differentContent ? "不同內容" : "原始意見"));
            Check(responses.Count(x => x.IsSuccessStatusCode) == (differentContent ? 1 : 2), "Concurrent duplicate command outcome");
            if (differentContent) Check(responses.Count(x => (int)x.StatusCode == 409) == 1, "Concurrent mismatched payload rejected");
            else
            {
                var results = await Task.WhenAll(responses.Select(Success));
                Check(results.Count(x => x.Replayed) == 1, "Losing concurrent request replays winner");
                Check(results[0] with { Replayed = false } == results[1] with { Replayed = false }, "Concurrent responses use one snapshot");
            }
            Check(await db.ApprovalActions.CountAsync(x => x.ApprovalTaskId == task.Id) == 1, "Parallel calls create one action");
            Check(await db.ApprovalTasks.CountAsync(x => x.WorkflowInstanceId == task.WorkflowInstanceId) == 2, "Parallel calls create one replacement task");
        }

        var failed = await Seed();
        var failureKey = $"failure-{Guid.NewGuid():N}";
        barrier.FailReceiptKey = failureKey;
        Check((int)(await Send(failed, "delegate", failureKey)).StatusCode == 500, "Receipt write failure is not acknowledged");
        Check(!await db.ApprovalActions.AnyAsync(x => x.ApprovalTaskId == failed.Id), "Failed receipt rolls back action");
        Check(await db.ApprovalTasks.CountAsync(x => x.WorkflowInstanceId == failed.WorkflowInstanceId) == 1, "Failed receipt rolls back replacement task");
        Check(!await db.AuditLogs.AnyAsync(x => x.EntityId == failed.Id.ToString()), "Failed receipt rolls back audit");
        var failedRequestId = await db.WorkflowInstances.Where(x => x.Id == failed.WorkflowInstanceId).Select(x => x.RequestId).SingleAsync();
        Check(!await db.EmailNotifications.AnyAsync(x => x.RequestId == failedRequestId), "Failed receipt rolls back notification");
        await Success(await Send(failed, "delegate", failureKey));

        var legacy = await Seed();
        db.ApprovalActions.Add(legacy.Approve(assigneeId, "舊紀錄", "legacy-receipt", now));
        await db.SaveChangesAsync();
        Check((int)(await Send(legacy, "approve", "legacy-receipt", "舊紀錄")).StatusCode == 409, "Legacy records never invent a historical response");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"FAIL: {message}");
    }
}
