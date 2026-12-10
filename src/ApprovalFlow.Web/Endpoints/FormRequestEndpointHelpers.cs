using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

internal static class FormRequestEndpointHelpers
{
    public static string GenerateRequestNumber(string prefix) =>
        $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..21].ToUpperInvariant();

    public static IResult? ValidateIfMatch(HttpRequest request, FormRequest formRequest)
        => Concurrency.ConcurrencyResponses.ValidateVersion(request, formRequest.RowVersion);

    public static async Task<bool> CanReadAsync(
        FormRequest request,
        UserProfile user,
        HttpContext httpContext,
        ApprovalFlowDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (request.ApplicantId == user.Id
            || (user.IsSystemAdministrator
                && httpContext.User.IsInRole(Security.AuthorizationPolicies.AdministratorRole)))
        {
            return true;
        }

        if (request.Status == FormRequestStatus.Draft) return false;

        return await dbContext.ApprovalTasks.AnyAsync(
            x => x.WorkflowInstance.RequestId == request.Id
                  && (x.AssigneeId == user.Id || x.ScheduledProxyOriginalUserId == user.Id),
            cancellationToken)
            || await dbContext.WorkflowAssigneeHandoffs.AnyAsync(x =>
                x.WorkflowInstance.RequestId == request.Id && x.SuccessorUserId == user.Id, cancellationToken);
    }

    public static IResult ValidationProblem(string key, string message) =>
        Results.ValidationProblem(
            new Dictionary<string, string[]> { [key] = [message] },
            statusCode: StatusCodes.Status422UnprocessableEntity);

    public static async Task<IResult?> ValidateWorkflowSelectionAsync(
        Guid? workflowDefinitionId,
        string formType,
        ApprovalFlowDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (workflowDefinitionId is null)
        {
            return null;
        }

        var valid = await dbContext.WorkflowDefinitions.AnyAsync(
            x => x.Id == workflowDefinitionId
                && x.FormType == formType
                && x.IsActive
                && x.IsSelectable
                && x.Versions.Any(v =>
                    v.Status == Domain.Enums.WorkflowVersionStatus.Published),
            cancellationToken);
        return valid
            ? null
            : ValidationProblem(
                "workflowDefinitionId",
                "選擇的簽核流程不存在、尚未發布或不適用於此表單。");
    }

    public static AttachmentResponse MapAttachment(Attachment attachment) =>
        new(
            attachment.Id,
            attachment.FileName,
            attachment.ContentType,
            attachment.Size,
            attachment.ScanStatus.ToString());

    public static string EncodeRowVersion(FormRequest request) =>
        Convert.ToBase64String(request.RowVersion);
}
