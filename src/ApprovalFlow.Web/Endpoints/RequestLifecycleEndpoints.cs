using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Auditing;
using ApprovalFlow.Web.Concurrency;
using Microsoft.EntityFrameworkCore;
using ApprovalFlow.Application.Notifications;

namespace ApprovalFlow.Web.Endpoints;

public static class RequestLifecycleEndpoints
{
    public static IEndpointRouteBuilder MapRequestLifecycleEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/requests").RequireAuthorization();
        group.MapGet("/{id:guid}/lifecycle", async (Guid id, HttpContext context,
            ApprovalFlowDbContext db, CancellationToken token) =>
        {
            var user = await EndpointUserResolver.FindCurrentUserAsync(context, db, token);
            if (user is null) return Results.Forbid();
            var request = await db.FormRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token);
            if (request is null) return Results.NotFound();
            if (!await FormRequestEndpointHelpers.CanReadAsync(request, user, context, db, token)) return Results.Forbid();
            var owns = request.ApplicantId == user.Id;
            var hasWorkflow = await db.WorkflowInstances.AnyAsync(x => x.RequestId == id, token);
            return Results.Ok(new RequestLifecycleResponse(id, request.Status.ToString(), Convert.ToBase64String(request.RowVersion),
                owns && request.Status == FormRequestStatus.Draft && request.SubmittedAtUtc is null && !hasWorkflow,
                owns && request.Status is (FormRequestStatus.InReview or FormRequestStatus.Returned) && hasWorkflow));
        });
        group.MapPost("/{id:guid}/delete-draft", async (Guid id, RequestLifecycleCommandRequest body,
            HttpContext context, ApprovalFlowDbContext db, CancellationToken token) =>
        {
            var user = await EndpointUserResolver.FindCurrentUserAsync(context, db, token);
            if (user is null) return Results.Forbid();
            if (string.IsNullOrWhiteSpace(body.Reason) || body.Reason.Trim().Length > 500)
                return FormRequestEndpointHelpers.ValidationProblem("reason", "請填寫 500 字元以內的刪除原因。");
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var request = await db.FormRequests.SingleOrDefaultAsync(x => x.Id == id, token);
            if (request is null) return Results.NotFound();
            if (request.ApplicantId != user.Id) return Results.Forbid();
            var error = ConcurrencyResponses.ValidateVersion(context.Request, request.RowVersion);
            if (error is not null) return error;
            if (request.Status != FormRequestStatus.Draft || request.SubmittedAtUtc is not null
                || await db.WorkflowInstances.AnyAsync(x => x.RequestId == id, token))
                return FormRequestEndpointHelpers.ValidationProblem("status", "只能刪除從未送出的草稿，曾送出案件需使用撤回或取消。");
            var now = DateTime.UtcNow;
            var stoppedNotificationIds = await CancelPendingNotificationsAsync(db, id, token);
            request.DeleteDraft(user.Id, now);
            await AuditLogWriter.AddAsync(db, context, "Request.DraftDeleted", nameof(FormRequest), id.ToString(),
                new { request.RequestNo, request.RequestType, reason = body.Reason.Trim(), request.DeletedAtUtc,
                    stoppedNotificationIds }, now, token);
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return Results.NoContent();
        });

        group.MapPost("/{id:guid}/withdraw", async (Guid id, RequestLifecycleCommandRequest body,
            HttpContext context, ApprovalFlowDbContext db, CancellationToken token) =>
        {
            var user = await EndpointUserResolver.FindCurrentUserAsync(context, db, token);
            if (user is null) return Results.Forbid();
            if (string.IsNullOrWhiteSpace(body.Reason) || body.Reason.Trim().Length > 500)
                return FormRequestEndpointHelpers.ValidationProblem("reason", "請填寫 500 字元以內的撤回原因。");
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var request = await db.FormRequests.Include(x => x.WorkflowInstance).ThenInclude(x => x!.Tasks)
                .SingleOrDefaultAsync(x => x.Id == id, token);
            if (request is null) return Results.NotFound();
            if (request.ApplicantId != user.Id) return Results.Forbid();
            var error = ConcurrencyResponses.ValidateVersion(context.Request, request.RowVersion);
            if (error is not null) return error;
            if (request.Status is not (FormRequestStatus.InReview or FormRequestStatus.Returned))
                return FormRequestEndpointHelpers.ValidationProblem("status", "只能撤回未結案的簽核中或退回案件；已核准案件不開放取消。");
            var workflow = request.WorkflowInstance;
            if (workflow is null || workflow.Status != request.Status)
                return Results.Conflict(new { message = "案件與流程狀態不一致，請聯絡管理員確認。" });
            var now = DateTime.UtcNow;
            var reason = body.Reason.Trim();
            var openTasks = workflow.Tasks.Where(x => x.Status is ApprovalTaskStatus.Pending or ApprovalTaskStatus.Waiting).ToList();
            var stoppedNotificationIds = await CancelPendingNotificationsAsync(db, id, token);
            request.Withdraw(user.Id, reason, now);
            workflow.MarkWithdrawn();
            foreach (var task in openTasks) task.Cancel(now);
            var recipientIds = workflow.Tasks.Select(x => x.AssigneeId).Append(user.Id).Distinct().ToList();
            var recipients = await db.Users.Where(x => recipientIds.Contains(x.Id) && x.IsActive && !x.PersonnelReviewRequired)
                .ToListAsync(token);
            foreach (var recipient in recipients)
                db.EmailNotifications.Add(EmailNotificationTemplates.Withdrawn(request, recipient, reason, now));
            await AuditLogWriter.AddAsync(db, context, "Request.Withdrawn", nameof(FormRequest), id.ToString(),
                new { request.RequestNo, reason, workflowId = workflow.Id, workflow.CurrentRound,
                    cancelledTaskIds = openTasks.Select(x => x.Id), stoppedNotificationIds,
                    recipientUserIds = recipients.Select(x => x.Id) }, now, token);
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return Results.NoContent();
        });
        return endpoints;
    }

    private static async Task<List<Guid>> CancelPendingNotificationsAsync(ApprovalFlowDbContext db, Guid id, CancellationToken token)
    {
        var notifications = await db.EmailNotifications.Where(x => x.RequestId == id
            && (x.Status == EmailNotificationStatus.Pending || x.Status == EmailNotificationStatus.Failed)).ToListAsync(token);
        foreach (var notification in notifications) notification.CancelUnsent();
        return notifications.Select(x => x.Id).ToList();
    }
}
