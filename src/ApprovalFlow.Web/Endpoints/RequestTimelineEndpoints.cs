using ApprovalFlow.Contracts;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class RequestTimelineEndpoints
{
    public static IEndpointRouteBuilder MapRequestTimelineEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/requests/{id:guid}/timeline", async (
            Guid id,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var user = await EndpointUserResolver.FindCurrentUserAsync(
                httpContext,
                dbContext,
                cancellationToken);
            if (user is null)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "帳號尚未建立或已停用");
            }

            var request = await dbContext.FormRequests
                .AsNoTracking()
                .AsSplitQuery()
                .Include(x => x.WorkflowInstance).ThenInclude(x => x!.AssigneeHandoffs)
                .Include(x => x.WorkflowInstance)
                    .ThenInclude(x => x!.Tasks)
                        .ThenInclude(x => x.Assignee)
                .Include(x => x.WorkflowInstance)
                    .ThenInclude(x => x!.Tasks)
                        .ThenInclude(x => x.Actions)
                            .ThenInclude(x => x.Actor)
                .Include(x => x.WorkflowInstance)
                    .ThenInclude(x => x!.Tasks)
                        .ThenInclude(x => x.Actions)
                            .ThenInclude(x => x.Principal)
                .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (request is null)
            {
                return Results.NotFound();
            }

            if (!await FormRequestEndpointHelpers.CanReadAsync(
                    request,
                    user,
                    httpContext,
                    dbContext,
                    cancellationToken))
            {
                return Results.Forbid();
            }

            var workflow = request.WorkflowInstance;
            var withdrawal = request.WithdrawnAtUtc is { } withdrawnAt && request.WithdrawnByUserId is { } withdrawnBy
                ? new RequestWithdrawalResponse(withdrawnBy,
                    await dbContext.Users.Where(x => x.Id == withdrawnBy).Select(x => x.DisplayName).SingleAsync(cancellationToken),
                    request.WithdrawalReason ?? "", DateTime.SpecifyKind(withdrawnAt, DateTimeKind.Utc)) : null;
            var handoffs = workflow?.AssigneeHandoffs.ToList() ?? [];
            var handoffUserIds = handoffs.SelectMany(x => new[] { x.PreviousUserId, x.SuccessorUserId, x.ActorId }).Distinct().ToList();
            handoffUserIds.AddRange(workflow?.Tasks.Where(x => x.ScheduledProxyOriginalUserId != null)
                .Select(x => x.ScheduledProxyOriginalUserId!.Value) ?? []);
            var handoffNames = await dbContext.Users.AsNoTracking().Where(x => handoffUserIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);
            var rounds = workflow?.Tasks
                .GroupBy(x => x.Round)
                .OrderBy(x => x.Key)
                .Select(group => new ApprovalRoundResponse(
                    group.Key,
                    group.OrderBy(x => x.Sequence)
                        .ThenBy(x => x.CreatedAtUtc)
                        .Select(task => new ApprovalTimelineTaskResponse(
                            task.Id,
                            task.Sequence,
                            task.StepName,
                            task.AssigneeId,
                            task.Assignee.DisplayName,
                            task.Status.ToString(),
                            task.CreatedAtUtc,
                            task.CompletedAtUtc,
                            task.Actions
                                .OrderBy(x => x.CreatedAtUtc)
                                .Select(action => new ApprovalActionResponse(
                                    action.Id,
                                    action.ActionType.ToString(),
                                    action.ActorId,
                                    action.Actor.DisplayName,
                                    action.PrincipalId,
                                    action.Principal?.DisplayName,
                                    action.Comment,
                                    action.CreatedAtUtc))
                                .ToList(), task.WorkflowStepId, task.DelegatedFromTaskId,
                            task.ResubmittedFromTaskId, task.RestartedForConditionChange,
                            task.ActivatedAtUtc is { } activated ? DateTime.SpecifyKind(activated, DateTimeKind.Utc) : null,
                            task.DueAtUtc is { } due ? DateTime.SpecifyKind(due, DateTimeKind.Utc) : null,
                            task.ScheduledProxySettingId, task.ScheduledProxyOriginalUserId,
                            task.ScheduledProxyOriginalUserId is { } original ? handoffNames.GetValueOrDefault(original, "原簽核人") : null,
                            task.ScheduledProxyDecision))
                        .ToList()))
                .ToList() ?? [];

            return Results.Ok(new RequestTimelineResponse(
                request.Id,
                request.RequestNo,
                request.RequestType.ToString(),
                request.Status.ToString(),
                workflow?.WorkflowName,
                workflow?.DefinitionVersion,
                workflow?.CurrentRound ?? 0,
                rounds, workflow?.LastReturnedTaskId,
                handoffs.OrderBy(x => x.CreatedAtUtc).Select(x => new WorkflowAssigneeHandoffResponse(
                    x.PreviousUserId, handoffNames.GetValueOrDefault(x.PreviousUserId, "原簽核人"),
                    x.SuccessorUserId, handoffNames.GetValueOrDefault(x.SuccessorUserId, "接手人"),
                    x.ActorId, handoffNames.GetValueOrDefault(x.ActorId, "管理員"), x.Reason, x.CreatedAtUtc)).ToList(), withdrawal));
        }).RequireAuthorization();

        return endpoints;
    }
}
