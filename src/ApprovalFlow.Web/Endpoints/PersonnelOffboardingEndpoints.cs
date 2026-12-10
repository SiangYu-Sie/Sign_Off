using System.Data;
using ApprovalFlow.Application.Notifications;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Auditing;
using ApprovalFlow.Web.Concurrency;
using ApprovalFlow.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

internal static class PersonnelOffboardingEndpoints
{
    public static void MapOffboarding(RouteGroupBuilder group)
    {
        group.MapGet("/users/{id:guid}/deactivation-preview", async (Guid id,
            ApprovalFlowDbContext db, CancellationToken token) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            var inventory = await OffboardingInventory.LoadAsync(db, id, token);
            var result = inventory is null ? Results.NotFound() : Results.Ok(inventory.Map());
            await transaction.CommitAsync(token);
            return result;
        });

        group.MapPost("/users/{id:guid}/deactivate", async (Guid id, DeactivateUserRequest body,
            HttpContext context, ApprovalFlowDbContext db, CancellationToken token) =>
        {
            if (id == context.User.GetUserProfileId())
                return Problem("不能停用目前正在操作的管理員帳號。");
            if (string.IsNullOrWhiteSpace(body.Reason) || body.Reason.Trim().Length > 500)
                return Problem("請填寫 500 字元以內的停用／交接原因。");
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            var inventory = await OffboardingInventory.LoadAsync(db, id, token);
            if (inventory is null) return Results.NotFound();
            var versionError = AdministrationVersion.Validate(context.Request, inventory.Source.RowVersion);
            if (versionError is not null) return versionError;
            if (!string.Equals(body.PreviewHash, inventory.Hash(), StringComparison.Ordinal))
                return Results.Problem(statusCode: 409, title: "盤點後資料已變更，請重新載入並盤點。",
                    extensions: new Dictionary<string, object?> { ["code"] = "concurrency_conflict" });
            if (inventory.TemplateSteps.Count > 0)
                return Problem("正式流程仍指定此人，請先發布修正版或停用該流程，再重新盤點。");
            if (inventory.HasInconsistentCases || inventory.Tasks.Any(task => !OffboardingInventory.CanHandOff(task)))
                return Problem("未完成工作或案件狀態不一致，請先確認資料再交接。");

            var needsSuccessor = inventory.Tasks.Count + inventory.Reports.Count + inventory.Units.Count + inventory.Instances.Count > 0;
            UserProfile? successor = null;
            if (needsSuccessor || body.SuccessorUserId.HasValue)
            {
                successor = await db.Users.SingleOrDefaultAsync(x => x.Id == body.SuccessorUserId, token);
                if (successor is null || successor.Id == id || !successor.IsActive || successor.PersonnelReviewRequired)
                    return Problem("請指定已啟用、資料已確認且不同於停用人員的接手人。");
                if (inventory.Tasks.Any(x => x.WorkflowInstance.Request.ApplicantId == successor.Id)
                    || inventory.Instances.Any(x => x.Request.ApplicantId == successor.Id))
                    return Problem("接手人不能是任何受影響案件的申請人，請改選接手人。");

                var graph = await db.Users.ToDictionaryAsync(x => x.Id, x => x.ManagerId, token);
                foreach (var report in inventory.Reports) graph[report.Id] = successor.Id;
                foreach (var report in inventory.Reports)
                {
                    var visited = new HashSet<Guid>();
                    Guid? cursor = report.Id;
                    while (cursor.HasValue && graph.TryGetValue(cursor.Value, out var parent))
                    {
                        if (!visited.Add(cursor.Value))
                            return Problem("交接將形成主管循環。請先調整接手人的直屬主管，再重新盤點。");
                        cursor = parent;
                    }
                }
                if (inventory.Instances.Any(x => x.ResolveAssignee(successor.Id) != successor.Id
                    || x.AssigneeHandoffs.Any(h => h.PreviousUserId == id)))
                    return Problem("接手人與既有案件交接紀錄衝突，請改選或先確認交接歷程。");
            }

            var now = DateTime.UtcNow;
            var actorId = context.User.GetUserProfileId()!.Value;
            var reason = body.Reason.Trim();
            var replacements = new List<object>();
            foreach (var task in inventory.Tasks)
            {
                var handoff = task.HandOff(actorId, successor!.Id, reason, now);
                db.ApprovalActions.Add(handoff.Action);
                db.ApprovalTasks.Add(handoff.Replacement);
                replacements.Add(new { previousTaskId = task.Id, taskId = handoff.Replacement.Id,
                    task.WorkflowInstanceId, previousUserId = id, successorUserId = successor.Id });
                if (handoff.Replacement.Status == ApprovalTaskStatus.Pending)
                    db.EmailNotifications.Add(EmailNotificationTemplates.AwaitingApproval(task.WorkflowInstance.Request,
                        successor, now, delegated: true));
            }
            try
            {
                foreach (var instance in inventory.Instances)
                {
                    db.WorkflowAssigneeHandoffs.Add(instance.HandOffAssignee(id, successor!.Id, actorId, reason, now));
                    instance.Request.RecordWorkflowChange(now);
                }
            }
            catch (DomainException exception) { return Problem(exception.Message); }
            foreach (var report in inventory.Reports) report.AssignManager(successor!.Id);
            foreach (var unit in inventory.Units) unit.AssignManager(successor!.Id);
            var previousIsActive = inventory.Source.IsActive;
            inventory.Source.CompleteOffboarding();
            await AuditLogWriter.AddAsync(db, context, "UserProfile.Offboarded", nameof(UserProfile), id.ToString(),
                new { previousIsActive, successorUserId = successor?.Id, reason, body.PreviewHash, replacements,
                    reportIds = inventory.Reports.Select(x => x.Id), departmentIds = inventory.Units.Select(x => x.Id),
                    workflowInstanceIds = inventory.Instances.Select(x => x.Id) }, now, token);
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return Results.NoContent();
        });
    }

    private static IResult Problem(string title) => Results.Problem(statusCode: 422, title: title);
}
