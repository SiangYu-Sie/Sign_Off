using System.Text.Json;
using System.Globalization;
using ApprovalFlow.Application.Scheduling;
using ApprovalFlow.Domain.Scheduling;
using ApprovalFlow.Web.Concurrency;
using ApprovalFlow.Contracts;
using ApprovalFlow.Application.Notifications;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Auditing;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class ApprovalTaskEndpoints
{
    public static IEndpointRouteBuilder MapApprovalTaskEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/tasks/inbox", (
            int? page,
            int? pageSize,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
            ListTasksAsync(
                false,
                page,
                pageSize,
                httpContext,
                dbContext,
                cancellationToken)).RequireAuthorization();

        endpoints.MapGet("/api/tasks/completed", (
            int? page,
            int? pageSize,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
            ListTasksAsync(
                true,
                page,
                pageSize,
                httpContext,
                dbContext,
                cancellationToken)).RequireAuthorization();

        endpoints.MapPost("/api/tasks/{id:guid}/approve", (
            Guid id,
            ApprovalCommandRequest command,
            HttpRequest request,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
            ProcessAsync(
                id,
                ApprovalActionType.Approve,
                command.Comment,
                null,
                request,
                httpContext,
                dbContext,
                cancellationToken)).RequireAuthorization();

        endpoints.MapPost("/api/tasks/{id:guid}/return", (
            Guid id,
            ApprovalCommandRequest command,
            HttpRequest request,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
            ProcessAsync(
                id,
                ApprovalActionType.Return,
                command.Comment,
                null,
                request,
                httpContext,
                dbContext,
                cancellationToken)).RequireAuthorization();

        endpoints.MapPost("/api/tasks/{id:guid}/reject", (
            Guid id,
            ApprovalCommandRequest command,
            HttpRequest request,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
            ProcessAsync(
                id,
                ApprovalActionType.Reject,
                command.Comment,
                null,
                request,
                httpContext,
                dbContext,
                cancellationToken)).RequireAuthorization();

        endpoints.MapPost("/api/tasks/{id:guid}/delegate", (
            Guid id,
            DelegateApprovalTaskRequest command,
            HttpRequest request,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
            ProcessAsync(
                id,
                ApprovalActionType.Delegate,
                command.Comment,
                command.DelegateUserId,
                request,
                httpContext,
                dbContext,
                cancellationToken)).RequireAuthorization();

        return endpoints;
    }

    private static async Task<IResult> ListTasksAsync(
        bool completed,
        int? requestedPage,
        int? requestedPageSize,
        HttpContext httpContext,
        ApprovalFlowDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var user = await EndpointUserResolver.FindCurrentUserAsync(
            httpContext,
            dbContext,
            cancellationToken);
        if (user is null)
        {
            return AccountNotProvisioned();
        }

        var page = Math.Max(requestedPage ?? 1, 1);
        var pageSize = Math.Clamp(requestedPageSize ?? 20, 1, 100);
        var query = dbContext.ApprovalTasks
            .AsNoTracking()
            .Include(x => x.WorkflowInstance.Request.Applicant)
            .Where(x => x.AssigneeId == user.Id);
        query = completed
            ? query.Where(x => x.Actions.Any(action => action.ActorId == user.Id))
            : query.Where(x => x.Status == ApprovalTaskStatus.Pending
                && x.WorkflowInstance.Status == FormRequestStatus.InReview
                && x.WorkflowInstance.Request.Status == FormRequestStatus.InReview
                && x.Round == x.WorkflowInstance.CurrentRound
                && x.WorkflowInstance.Request.ApplicantId != user.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var tasks = await query
            .OrderByDescending(x => completed ? x.CompletedAtUtc : x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return Results.Ok(new ApprovalTaskListResponse(
            page,
            pageSize,
            totalCount,
            tasks.Select(MapTask).ToList()));
    }

    private static async Task<IResult> ProcessAsync(
        Guid taskId,
        ApprovalActionType actionType,
        string? comment,
        Guid? delegateUserId,
        HttpRequest request,
        HttpContext httpContext,
        ApprovalFlowDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var user = await EndpointUserResolver.FindCurrentUserAsync(
            httpContext,
            dbContext,
            cancellationToken);
        if (user is null)
        {
            return AccountNotProvisioned();
        }

        var idempotencyResult = ReadIdempotencyKey(request);
        if (idempotencyResult.Error is not null)
        {
            return idempotencyResult.Error;
        }

        var idempotencyKey = idempotencyResult.Key!;
        comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        var commandHash = ApprovalCommandReceipt.Hash(taskId, actionType, comment, delegateUserId);
        var existingResult = await TryReplayAsync(dbContext, user.Id, idempotencyKey, commandHash, cancellationToken);
        if (existingResult is not null) return existingResult;
        if (comment?.Length > 1000)
            return Results.ValidationProblem(new Dictionary<string, string[]>
                { ["comment"] = ["簽核意見不可超過 1000 個字元。"] }, statusCode: 422);

        var task = await dbContext.ApprovalTasks
            .Include(x => x.WorkflowInstance.Request.Applicant)
            .Include(x => x.WorkflowInstance.Request.DynamicFormData)
            .Include(x => x.WorkflowInstance.Request.FormDefinition)
            .SingleOrDefaultAsync(x => x.Id == taskId, cancellationToken);
        if (task is null)
        {
            return Results.NotFound();
        }

        if (task.AssigneeId != user.Id)
        {
            return Results.Forbid();
        }

        if (task.WorkflowInstance.Request.ApplicantId == user.Id) return Results.Forbid();

        var concurrency = ValidateIfMatch(request, task);
        if (concurrency is not null || task.Status != ApprovalTaskStatus.Pending
            || task.WorkflowInstance.Status != FormRequestStatus.InReview
            || task.WorkflowInstance.Request.Status != FormRequestStatus.InReview
            || task.Round != task.WorkflowInstance.CurrentRound)
        {
            // Another request may have committed between the receipt lookup and the task read.
            var winner = await TryReplayAsync(dbContext, user.Id, idempotencyKey, commandHash, cancellationToken);
            if (winner is not null) return winner;
            return concurrency ?? Results.Conflict(new
            {
                message = "此簽核工作目前不可處理，請重新載入待辦。"
            });
        }

        if (actionType is ApprovalActionType.Return or ApprovalActionType.Reject
            && string.IsNullOrWhiteSpace(comment))
        {
            return Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["comment"] = ["退回或駁回時必須填寫原因。"]
                },
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }

        UserProfile? delegateUser = null;
        if (actionType == ApprovalActionType.Delegate)
        {
            if (delegateUserId is null)
            {
                return Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["delegateUserId"] = ["請指定轉簽人。"]
                    },
                    statusCode: StatusCodes.Status422UnprocessableEntity);
            }

            delegateUser = await dbContext.Users.SingleOrDefaultAsync(
                x => x.Id == delegateUserId,
                cancellationToken);
            if (delegateUser is null)
            {
                return Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["delegateUserId"] = ["轉簽人不存在。"]
                    },
                    statusCode: StatusCodes.Status422UnprocessableEntity);
            }

            var delegateTargetError = ValidateDelegateTarget(
                delegateUser,
                user.Id,
                task.WorkflowInstance.Request.ApplicantId);
            if (delegateTargetError is not null)
            {
                return Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["delegateUserId"] = [delegateTargetError]
                    },
                    statusCode: StatusCodes.Status422UnprocessableEntity);
            }
        }

        var now = DateTime.UtcNow;
        task.WorkflowInstance.Request.RecordWorkflowChange(now);
        Guid? nextTaskId = null;
        ApprovalAction action;
        switch (actionType)
        {
            case ApprovalActionType.Approve:
                var nextTask = await dbContext.ApprovalTasks
                    .Include(x => x.Assignee)
                    .Where(x => x.WorkflowInstanceId == task.WorkflowInstanceId
                        && x.Round == task.Round
                        && x.Status == ApprovalTaskStatus.Waiting
                        && x.Sequence > task.Sequence)
                    .OrderBy(x => x.Sequence)
                    .FirstOrDefaultAsync(cancellationToken);
                if (nextTask is not null && (!nextTask.Assignee.IsActive
                    || nextTask.Assignee.PersonnelReviewRequired
                    || nextTask.AssigneeId == task.WorkflowInstance.Request.ApplicantId))
                    return FormRequestEndpointHelpers.ValidationProblem("approvalRoute",
                        "下一關簽核人已停用、資料待確認或為申請人，請聯絡管理員處理。");
                action = task.Approve(user.Id, comment, idempotencyKey, now);
                if (nextTask is null)
                {
                    task.WorkflowInstance.MarkApproved();
                    task.WorkflowInstance.Request.MarkApproved(now);
                    await AppendApprovedAttendanceCorrectionAsync(
                        task.WorkflowInstance.Request, dbContext, httpContext, now, cancellationToken);
                    dbContext.EmailNotifications.Add(
                        EmailNotificationTemplates.Approved(
                            task.WorkflowInstance.Request,
                            task.WorkflowInstance.Request.Applicant,
                            now));
                }
                else
                {
                    nextTask.Activate(now, ApprovalDeadlineCalculator.Calculate(now,
                        ApprovalTimingPolicy.FromJson(task.WorkflowInstance.DeadlinePolicyJson)));
                    var recipient = await ScheduledProxyAssignment.ApplyAsync(nextTask, task.WorkflowInstance.Request, nextTask.Assignee,
                        now, dbContext, httpContext, cancellationToken);
                    nextTaskId = nextTask.Id;
                    dbContext.EmailNotifications.Add(
                        EmailNotificationTemplates.AwaitingApproval(
                            task.WorkflowInstance.Request,
                            recipient,
                            now));
                }

                break;

            case ApprovalActionType.Return:
                action = task.Return(user.Id, comment!, idempotencyKey, now);
                await CancelOpenTasksAsync(task, now, dbContext, cancellationToken);
                task.WorkflowInstance.MarkReturned(task);
                task.WorkflowInstance.Request.MarkReturned(now);
                dbContext.EmailNotifications.Add(
                    EmailNotificationTemplates.Returned(
                        task.WorkflowInstance.Request,
                        task.WorkflowInstance.Request.Applicant,
                        comment!,
                        now));
                break;

            case ApprovalActionType.Reject:
                action = task.Reject(user.Id, comment!, idempotencyKey, now);
                await CancelOpenTasksAsync(task, now, dbContext, cancellationToken);
                task.WorkflowInstance.MarkRejected();
                task.WorkflowInstance.Request.MarkRejected(now);
                dbContext.EmailNotifications.Add(
                    EmailNotificationTemplates.Rejected(
                        task.WorkflowInstance.Request,
                        task.WorkflowInstance.Request.Applicant,
                        comment!,
                        now));
                break;

            case ApprovalActionType.Delegate:
                action = task.Delegate(
                    user.Id,
                    delegateUser!.Id,
                    comment,
                    idempotencyKey,
                    now);
                var replacement = task.CreateDelegatedTask(delegateUser.Id, now);
                dbContext.ApprovalTasks.Add(replacement);
                dbContext.EmailNotifications.Add(
                    EmailNotificationTemplates.AwaitingApproval(
                        task.WorkflowInstance.Request,
                        delegateUser,
                        now,
                        delegated: true));
                nextTaskId = replacement.Id;
                break;

            default:
                throw new InvalidOperationException("Unsupported approval action.");
        }

        dbContext.ApprovalActions.Add(action);
        await AuditLogWriter.AddAsync(
            dbContext,
            httpContext,
            $"ApprovalTask.{actionType}",
            nameof(ApprovalTask),
            task.Id.ToString(),
            new
            {
                action.Id,
                task.WorkflowInstance.RequestId,
                task.WorkflowInstanceId,
                task.Round,
                task.Sequence,
                task.WorkflowStepId,
                task.DelegatedFromTaskId,
                actionType = actionType.ToString(),
                delegateUserId,
                hasComment = !string.IsNullOrWhiteSpace(comment)
            },
            now,
            cancellationToken);
        // Persist the state change and the generated-version response in one transaction.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            var response = MapCommandResponse(task, nextTaskId, false);
            action.RecordCommandResult(commandHash, JsonSerializer.Serialize(response));
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.Ok(response);
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            dbContext.ChangeTracker.Clear();
            var winner = await TryReplayAsync(dbContext, user.Id, idempotencyKey, commandHash, cancellationToken);
            if (winner is not null)
                return winner;
            if (exception is DbUpdateConcurrencyException)
                return ConcurrencyResponses.Conflict();
            throw;
        }
    }

    private static async Task AppendApprovedAttendanceCorrectionAsync(
        FormRequest request,
        ApprovalFlowDbContext db,
        HttpContext httpContext,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (request.FormDefinition?.Code != "ATTENDANCE-PUNCH-CORRECTION") return;
        if (request.DynamicFormData is null)
            throw new InvalidOperationException("The approved attendance correction has no form data.");

        using var document = JsonDocument.Parse(request.DynamicFormData.ValuesJson);
        var values = document.RootElement;
        var timeText = values.GetProperty("occurredat").GetString();
        var typeText = values.GetProperty("punchtype").GetString();
        if (!DateTimeOffset.TryParse(timeText, CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces, out var occurredAt)
            || !Enum.TryParse<AttendancePunchType>(typeText, true, out var type)
            || !Enum.IsDefined(type)
            || occurredAt.UtcDateTime > now)
            throw new InvalidOperationException("The approved attendance correction contains invalid values.");

        var key = $"APPROVED-CORRECTION-{request.Id:N}";
        if (await db.AttendancePunchEvents.AnyAsync(
                x => x.UserId == request.ApplicantId && x.IdempotencyKey == key, cancellationToken))
            return;

        var correction = new AttendancePunchEvent(
            request.ApplicantId, type, key, "ApprovedCorrection", occurredAt.UtcDateTime);
        db.AttendancePunchEvents.Add(correction);
        await AuditLogWriter.AddAsync(db, httpContext, "AttendancePunchCorrection.Applied",
            nameof(AttendancePunchEvent), correction.Id.ToString(), new
            {
                request.Id, request.RequestNo, request.ApplicantId,
                type = type.ToString(), occurredAtUtc = occurredAt.UtcDateTime
            }, now, cancellationToken);
    }

    private static async Task<IResult?> TryReplayAsync(ApprovalFlowDbContext db, Guid actorId,
        string key, string commandHash, CancellationToken cancellationToken)
    {
        var existing = await db.ApprovalActions.AsNoTracking().SingleOrDefaultAsync(
            x => x.ActorId == actorId && x.IdempotencyKey == key, cancellationToken);
        return existing is null ? null : ApprovalCommandReceipt.Replay(existing, commandHash);
    }

    private static async Task CancelOpenTasksAsync(
        ApprovalTask currentTask,
        DateTime occurredAtUtc,
        ApprovalFlowDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var openTasks = await dbContext.ApprovalTasks
            .Where(x => x.WorkflowInstanceId == currentTask.WorkflowInstanceId
                && x.Round == currentTask.Round
                && x.Id != currentTask.Id
                && (x.Status == ApprovalTaskStatus.Pending
                    || x.Status == ApprovalTaskStatus.Waiting))
            .ToListAsync(cancellationToken);
        foreach (var openTask in openTasks)
        {
            openTask.Cancel(occurredAtUtc);
        }
    }

    private static string? ValidateDelegateTarget(
        UserProfile delegateUser,
        Guid currentAssigneeId,
        Guid applicantId)
    {
        if (!delegateUser.IsActive || delegateUser.PersonnelReviewRequired)
        {
            return "轉簽人未啟用或人員資料尚待確認。";
        }

        if (delegateUser.Id == currentAssigneeId)
        {
            return "不可轉簽給自己。";
        }

        if (delegateUser.Id == applicantId)
        {
            return "不可轉簽給案件申請人。";
        }

        return null;
    }

    private static (string? Key, IResult? Error) ReadIdempotencyKey(
        HttpRequest request)
    {
        if (!request.Headers.TryGetValue("Idempotency-Key", out var values)
            || string.IsNullOrWhiteSpace(values))
        {
            return (
                null,
                Results.Problem(
                    statusCode: StatusCodes.Status428PreconditionRequired,
                    title: "缺少 Idempotency-Key",
                    detail: "簽核命令必須提供唯一的 Idempotency-Key。"));
        }

        var key = values.ToString().Trim();
        return values.Count != 1 || key.Length > 100
            ? (
                null,
                Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["Idempotency-Key"] = ["長度不可超過 100 個字元。"]
                    },
                    statusCode: StatusCodes.Status422UnprocessableEntity))
            : (key, null);
    }

    private static IResult? ValidateIfMatch(
        HttpRequest request,
        ApprovalTask task)
        => ConcurrencyResponses.ValidateVersion(request, task.RowVersion);

    private static ApprovalTaskSummaryResponse MapTask(ApprovalTask task) =>
        new(
            task.Id,
            task.WorkflowInstance.RequestId,
            task.WorkflowInstance.Request.RequestNo,
            task.WorkflowInstance.Request.RequestType.ToString(),
            task.WorkflowInstance.Request.Status.ToString(),
            task.WorkflowInstance.Request.Applicant.DisplayName,
            task.Round,
            task.Sequence,
            task.StepName,
            task.Status.ToString(),
            task.CreatedAtUtc,
            task.DueAtUtc is { } due ? DateTime.SpecifyKind(due, DateTimeKind.Utc) : null,
            task.CompletedAtUtc,
            Convert.ToBase64String(task.RowVersion), task.WorkflowStepId, task.DelegatedFromTaskId,
            task.ResubmittedFromTaskId, task.RestartedForConditionChange,
            task.ActivatedAtUtc is { } activated ? DateTime.SpecifyKind(activated, DateTimeKind.Utc) : null);

    private static ApprovalCommandResponse MapCommandResponse(
        ApprovalTask task,
        Guid? nextTaskId,
        bool replayed) =>
        new(
            task.Id,
            task.Status.ToString(),
            task.WorkflowInstance.RequestId,
            task.WorkflowInstance.Request.Status.ToString(),
            nextTaskId,
            replayed,
            Convert.ToBase64String(task.RowVersion));

    private static IResult AccountNotProvisioned() =>
        Results.Problem(
            statusCode: StatusCodes.Status403Forbidden,
            title: "帳號尚未建立或已停用");
}
