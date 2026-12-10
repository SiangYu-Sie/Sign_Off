using ApprovalFlow.Application.Leave;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class LeaveRequestEndpoints
{
    public static IEndpointRouteBuilder MapLeaveRequestEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/leave-requests").RequireAuthorization();

        group.MapPost("/", async (
            SaveLeaveDraftRequest body,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            BusinessHourCalculator calculator,
            CancellationToken cancellationToken) =>
        {
            var user = await EndpointUserResolver.FindCurrentUserAsync(
                httpContext,
                dbContext,
                cancellationToken);
            if (user is null)
            {
                return AccountNotProvisioned();
            }

            var request = new FormRequest(
                FormRequestEndpointHelpers.GenerateRequestNumber("LEV"),
                RequestType.Leave,
                user.Id,
                user.OrganizationUnitId,
                DateTime.UtcNow);
            var leave = new LeaveRequest(request.Id);
            var validation = ApplyDraft(body, leave, calculator);
            if (validation is not null)
            {
                return validation;
            }
            var workflowValidation =
                await FormRequestEndpointHelpers.ValidateWorkflowSelectionAsync(
                    body.WorkflowDefinitionId,
                    RequestType.Leave.ToString(),
                    dbContext,
                    cancellationToken);
            if (workflowValidation is not null)
            {
                return workflowValidation;
            }
            request.SelectWorkflow(body.WorkflowDefinitionId);

            dbContext.FormRequests.Add(request);
            dbContext.LeaveRequests.Add(leave);
            await dbContext.SaveChangesAsync(cancellationToken);
            return Results.Created(
                $"/api/leave-requests/{request.Id}",
                Map(request, leave, []));
        });

        group.MapGet("/{id:guid}", async (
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
                return AccountNotProvisioned();
            }

            var request = await dbContext.FormRequests
                .AsNoTracking()
                .Include(x => x.LeaveRequest)
                .Include(x => x.Attachments)
                .SingleOrDefaultAsync(
                    x => x.Id == id && x.RequestType == RequestType.Leave,
                    cancellationToken);
            if (request?.LeaveRequest is null)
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

            return Results.Ok(Map(request, request.LeaveRequest, request.Attachments));
        });

        group.MapPut("/{id:guid}", async (
            Guid id,
            SaveLeaveDraftRequest body,
            HttpRequest httpRequest,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            BusinessHourCalculator calculator,
            CancellationToken cancellationToken) =>
        {
            var user = await EndpointUserResolver.FindCurrentUserAsync(
                httpContext,
                dbContext,
                cancellationToken);
            if (user is null)
            {
                return AccountNotProvisioned();
            }

            var request = await dbContext.FormRequests
                .Include(x => x.LeaveRequest)
                .Include(x => x.Attachments)
                .SingleOrDefaultAsync(
                    x => x.Id == id && x.RequestType == RequestType.Leave,
                    cancellationToken);
            if (request?.LeaveRequest is null)
            {
                return Results.NotFound();
            }

            if (request.ApplicantId != user.Id)
            {
                return Results.Forbid();
            }

            if (!request.IsEditable)
            {
                return Results.Conflict(new { message = "只有草稿或退回案件可以修改。" });
            }

            var concurrency = FormRequestEndpointHelpers.ValidateIfMatch(httpRequest, request);
            if (concurrency is not null)
            {
                return concurrency;
            }

            var validation = ApplyDraft(body, request.LeaveRequest, calculator);
            if (validation is not null)
            {
                return validation;
            }
            var workflowValidation =
                await FormRequestEndpointHelpers.ValidateWorkflowSelectionAsync(
                    body.WorkflowDefinitionId,
                    RequestType.Leave.ToString(),
                    dbContext,
                    cancellationToken);
            if (workflowValidation is not null)
            {
                return workflowValidation;
            }

            request.SelectWorkflow(body.WorkflowDefinitionId);
            request.Touch(DateTime.UtcNow);
            await dbContext.SaveChangesAsync(cancellationToken);
            return Results.Ok(Map(request, request.LeaveRequest, request.Attachments));
        });

        return endpoints;
    }

    private static IResult? ApplyDraft(
        SaveLeaveDraftRequest body,
        LeaveRequest leave,
        BusinessHourCalculator calculator)
    {
        LeaveType? leaveType = null;
        if (!string.IsNullOrWhiteSpace(body.LeaveType))
        {
            if (!Enum.TryParse<LeaveType>(body.LeaveType, true, out var parsedLeaveType))
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "leaveType",
                    "不支援的假別。");
            }

            leaveType = parsedLeaveType;
        }

        decimal? hours = body.StartAt is not null && body.EndAt is not null
            ? calculator.Calculate(body.StartAt.Value, body.EndAt.Value)
            : null;

        try
        {
            leave.Update(
                leaveType,
                body.StartAt?.UtcDateTime,
                body.EndAt?.UtcDateTime,
                hours,
                body.Reason,
                body.DelegateUserId);
        }
        catch (DomainException exception)
        {
            return FormRequestEndpointHelpers.ValidationProblem("dateRange", exception.Message);
        }

        return null;
    }

    private static LeaveRequestResponse Map(
        FormRequest request,
        LeaveRequest leave,
        IEnumerable<Attachment> attachments) =>
        new(
            request.Id,
            request.RequestNo,
            request.Status.ToString(),
            request.CurrentVersion,
            leave.LeaveType?.ToString(),
            leave.StartAtUtc is null ? null : new DateTimeOffset(leave.StartAtUtc.Value),
            leave.EndAtUtc is null ? null : new DateTimeOffset(leave.EndAtUtc.Value),
            leave.LeaveHours,
            leave.Reason,
            leave.DelegateUserId,
            request.SelectedWorkflowDefinitionId,
            attachments.Select(FormRequestEndpointHelpers.MapAttachment).ToList(),
            FormRequestEndpointHelpers.EncodeRowVersion(request));

    private static IResult AccountNotProvisioned() =>
        Results.Problem(
            statusCode: StatusCodes.Status403Forbidden,
            title: "帳號尚未開通或已停用");
}
