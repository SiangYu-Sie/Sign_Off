using ApprovalFlow.Application.Routing;
using ApprovalFlow.Application.Scheduling;
using System.Globalization;
using System.Text.Json;
using ApprovalFlow.Domain.Scheduling;
using ApprovalFlow.Application.Notifications;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Auditing;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class SubmitRequestEndpoints
{
    public static IEndpointRouteBuilder MapSubmitRequestEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/requests/{id:guid}/submit", async (
            Guid id,
            HttpRequest httpRequest,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            ApprovalRouteResolver routeResolver,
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
                .Include(x => x.Applicant)
                .Include(x => x.Department)
                .Include(x => x.LeaveRequest)
                .Include(x => x.PurchaseRequest).ThenInclude(x => x!.Items)
                .Include(x => x.DynamicFormData)
                .Include(x => x.FormDefinition)
                .Include(x => x.FormVersion)
                    .ThenInclude(x => x!.WorkflowBindings)
                .Include(x => x.FormVersion).ThenInclude(x => x!.Fields)
                .Include(x => x.Attachments)
                .Include(x => x.WorkflowInstance)
                    .ThenInclude(x => x!.Tasks)
                .Include(x => x.WorkflowInstance).ThenInclude(x => x!.AssigneeHandoffs)
                .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (request is null)
            {
                return Results.NotFound();
            }

            if (request.ApplicantId != user.Id)
            {
                return Results.Forbid();
            }

            if (!request.IsEditable)
            {
                return Results.Conflict(new { message = "只有草稿或退回案件可以送出。" });
            }

            var concurrency = FormRequestEndpointHelpers.ValidateIfMatch(httpRequest, request);
            if (concurrency is not null)
            {
                return concurrency;
            }

            var validation = await ValidateForSubmissionAsync(
                request,
                dbContext,
                cancellationToken);
            if (validation is not null)
            {
                return validation;
            }

            var workflow = request.WorkflowInstance;
            var rootManagerId = workflow is null
                ? await FindRootManagerIdAsync(request.DepartmentId, dbContext, cancellationToken)
                : workflow.OriginalRootManagerId;
            var now = DateTime.UtcNow;
            if (workflow is not null && !workflow.ApproverSnapshotCaptured)
                return ResubmissionHistoryProblem("此舊案件尚無原主管指派快照，請聯絡管理員確認後再重送。");
            var formType = request.RequestType == RequestType.Dynamic
                ? request.FormDefinition?.Code
                : request.RequestType.ToString();
            if (string.IsNullOrWhiteSpace(formType))
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "formDefinitionId", "動態表單版本資料不完整。");
            }
            var selectedDefinitionId = workflow?.WorkflowDefinitionId
                ?? request.SelectedWorkflowDefinitionId;
            if (selectedDefinitionId is null)
            {
                selectedDefinitionId = request.RequestType == RequestType.Dynamic
                    ? request.FormVersion!.WorkflowBindings
                        .Where(x => x.IsDefault)
                        .Select(x => (Guid?)x.WorkflowDefinitionId)
                        .FirstOrDefault()
                    : await dbContext.WorkflowDefinitions
                        .Where(x =>
                            x.FormType == formType
                            && x.IsActive
                            && x.IsDefault
                            && x.Versions.Any(v =>
                                v.Status == WorkflowVersionStatus.Published))
                        .OrderByDescending(x => x.UpdatedAtUtc)
                        .Select(x => (Guid?)x.Id)
                        .FirstOrDefaultAsync(cancellationToken);
            }

            if (selectedDefinitionId is null)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "workflowDefinitionId",
                    "此表單尚未設定已發布的預設簽核流程。");
            }

            if (request.RequestType == RequestType.Dynamic && workflow is null
                && !request.FormVersion!.WorkflowBindings.Any(x =>
                    x.WorkflowDefinitionId == selectedDefinitionId
                    && (x.IsSelectable || (request.SelectedWorkflowDefinitionId is null && x.IsDefault))))
                return FormRequestEndpointHelpers.ValidationProblem(
                    "workflowDefinitionId", "所選流程不屬於此申請鎖定的表單版本。");

            var definition = await dbContext.WorkflowDefinitions
                .Include(x => x.Versions)
                    .ThenInclude(x => x.Steps)
                        .ThenInclude(x => x.Conditions)
                .SingleOrDefaultAsync(
                    x => x.Id == selectedDefinitionId,
                    cancellationToken);
            if (definition is null
                || definition.FormType != formType
                || (workflow is null && !definition.IsActive))
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "workflowDefinitionId",
                    "選擇的簽核流程不存在、已停用或不適用於此表單。");
            }

            var workflowVersion = workflow?.WorkflowVersionId is not null
                ? definition.Versions.SingleOrDefault(
                    x => x.Id == workflow.WorkflowVersionId)
                : definition.Versions
                    .Where(x => x.Status == WorkflowVersionStatus.Published)
                    .OrderByDescending(x => x.VersionNumber)
                    .FirstOrDefault();
            if (workflowVersion is null)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "workflowDefinitionId",
                    "選擇的簽核流程尚未發布可用版本。");
            }

            var fieldValues = FormWorkflowFieldValues.From(request);
            var conditionHash = RouteConditionSnapshot.Hash(workflowVersion, fieldValues);
            ApprovalRoute route;
            var compatibility = request.RequestType == RequestType.Dynamic
                ? WorkflowCompatibilityChecks.Problem(WorkflowCompatibilityValidator.Validate(
                    WorkflowCompatibilityValidator.Conditions(workflowVersion),
                    WorkflowCompatibilityValidator.Fields(request.FormVersion!), request.FormVersion!.Fields.ToList()))
                : WorkflowCompatibilityChecks.Problem(WorkflowCompatibilityValidator.Validate(
                    WorkflowCompatibilityValidator.Conditions(workflowVersion), WorkflowFieldCatalog.Get(formType)));
            if (compatibility is not null) return compatibility;
            try
            {
                route = routeResolver.Resolve(
                    workflowVersion.Steps.Select(x =>
                        new WorkflowRouteStepDefinition(
                            x.Sequence,
                            x.Name,
                            x.AssigneeType,
                            x.AssigneeUserId,
                            x.Conditions.Select(c => new WorkflowRouteCondition(
                                c.FieldKey,
                                c.Operator,
                                c.ComparisonValue)).ToList(), x.Id)),
                    new WorkflowRouteContext(
                        request.ApplicantId,
                        workflow is null ? request.Applicant.ManagerId : workflow.OriginalDirectManagerId,
                        workflow is null ? request.Department.ManagerId : workflow.OriginalDepartmentManagerId,
                        workflow is null ? rootManagerId : workflow.OriginalRootManagerId,
                        fieldValues, workflow is null ? null : workflow.ResolveAssignee));
            }
            catch (DomainException exception)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "approvalRoute",
                    exception.Message);
            }

            var routeSteps = route.Steps.ToList();
            if (routeSteps.Count == 0)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "approvalRoute",
                    "目前表單內容沒有符合條件的簽核關卡。");
            }

            var round = 1;
            var firstSequence = 1;
            ResubmissionPlan? resubmission = null;
            if (workflow is null)
            {
                workflow = new WorkflowInstance(
                    request.Id,
                    definition.Id,
                    workflowVersion.Id,
                    definition.Name,
                    workflowVersion.VersionNumber,
                    now);
                dbContext.WorkflowInstances.Add(workflow);
                workflow.CaptureApprovers(request.Applicant.ManagerId, request.Department.ManagerId, rootManagerId);
                var timing = await dbContext.ApprovalTimingSettings.AsNoTracking().SingleAsync(cancellationToken);
                workflow.CaptureDeadlinePolicy(timing.PolicyJson);
            }
            else
            {
                try
                {
                    resubmission = ResubmissionPlanner.Plan(workflow, workflowVersion, routeSteps, conditionHash);
                }
                catch (DomainException exception)
                {
                    return ResubmissionHistoryProblem(exception.Message);
                }
                routeSteps = resubmission.Steps.ToList();
                firstSequence = routeSteps[0].Sequence;
                round = workflow.StartNextRound();
            }

            // Explicit handoffs can assign multiple distinct original steps to one
            // successor. Validate each person once while preserving every step.
            var approverIds = routeSteps.Select(x => x.ApproverId).Distinct().ToList();
            var approvers = await dbContext.Users
                .Where(x => approverIds.Contains(x.Id) && x.IsActive && !x.PersonnelReviewRequired)
                .ToDictionaryAsync(x => x.Id, cancellationToken);
            if (approvers.Count != approverIds.Count)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "approvalRoute",
                    "簽核路徑包含不存在、已停用或人員資料待確認的使用者。");
            }

            workflow.RecordConditionSnapshot(conditionHash);
            var deadlinePolicy = ApprovalTimingPolicy.FromJson(workflow.DeadlinePolicyJson);
            var steps = new List<ApprovalStepResponse>();
            UserProfile? firstApprover = null;
            for (var index = 0; index < routeSteps.Count; index++)
            {
                var routeStep = routeSteps[index];
                var approverId = routeStep.ApproverId;
                var task = new ApprovalTask(
                    workflow.Id,
                    approverId,
                    firstSequence + index,
                    now,
                    index == 0 ? ApprovalDeadlineCalculator.Calculate(now, deadlinePolicy) : null,
                    round,
                    index == 0,
                    routeStep.Name,
                    routeStep.WorkflowStepId);
                if (index == 0 && resubmission is not null)
                    task.RecordResubmission(resubmission.ReturnedTask, resubmission.RestartedForConditionChange);
                dbContext.ApprovalTasks.Add(task);
                if (index == 0)
                    firstApprover = await ScheduledProxyAssignment.ApplyAsync(task, request, approvers[approverId], now, dbContext, httpContext, cancellationToken);
                steps.Add(new ApprovalStepResponse(
                    firstSequence + index,
                    routeStep.Name,
                    task.AssigneeId,
                    (index == 0 ? firstApprover! : approvers[approverId]).DisplayName));
            }

            request.Submit(now);
            dbContext.EmailNotifications.Add(
                EmailNotificationTemplates.AwaitingApproval(
                    request,
                    firstApprover!,
                    now));
            await AuditLogWriter.AddAsync(dbContext, httpContext, "Request.Submitted",
                nameof(FormRequest), request.Id.ToString(), new
                {
                    workflow.Id, workflow.CurrentRound, workflow.WorkflowVersionId,
                    sourceTaskId = resubmission?.ReturnedTask.Id,
                    restartedForConditionChange = resubmission?.RestartedForConditionChange ?? false,
                    firstWorkflowStepId = routeSteps[0].WorkflowStepId,
                    conditionHash
                }, now, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            return Results.Ok(new SubmitRequestResponse(
                request.Id,
                request.RequestNo,
                request.Status.ToString(),
                steps));
        }).RequireAuthorization();

        return endpoints;
    }

    private static async Task<IResult?> ValidateForSubmissionAsync(
        FormRequest request,
        ApprovalFlowDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (request.Attachments.Any(
                x => x.ScanStatus != AttachmentScanStatus.Clean))
        {
            return FormRequestEndpointHelpers.ValidationProblem(
                "attachments",
                "所有附件都必須通過安全掃描後才能送出。");
        }

        if (request.RequestType == RequestType.Leave)
        {
            var leave = request.LeaveRequest;
            if (leave?.LeaveType is null
                || leave.StartAtUtc is null
                || leave.EndAtUtc is null
                || leave.LeaveHours is null
                || string.IsNullOrWhiteSpace(leave.Reason)
                || leave.DelegateUserId is null)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "leaveRequest",
                    "假別、起訖時間、事由與工作代理人皆為必填。");
            }

            if (leave.DelegateUserId == request.ApplicantId)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "delegateUserId",
                    "工作代理人不可為申請人本人。");
            }

            if (!await dbContext.Users.AnyAsync(
                    x => x.Id == leave.DelegateUserId && x.IsActive && !x.PersonnelReviewRequired,
                    cancellationToken))
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "delegateUserId",
                    "工作代理人不存在或已停用。");
            }

            var requiresAttachment =
                leave.LeaveType is LeaveType.Marriage or LeaveType.Bereavement
                || (leave.LeaveType == LeaveType.Sick && leave.LeaveHours > 16m);
            if (requiresAttachment && request.Attachments.Count == 0)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "attachments",
                    "病假超過兩天，以及婚假、喪假必須上傳附件。");
            }

            return null;
        }

        if (request.RequestType == RequestType.Dynamic)
        {
            if (request.DynamicFormData is null || request.FormVersion is null)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "dynamicForm", "動態表單資料不完整。");
            }

            var values = System.Text.Json.JsonSerializer.Deserialize<
                Dictionary<string, object?>>(request.DynamicFormData.ValuesJson) ?? [];
            var fieldValidation = DynamicFormRequestEndpoints.ValidateValues(
                values, request.FormVersion.Fields, true);
            if (fieldValidation is not null) return fieldValidation;

            using var document = JsonDocument.Parse(request.DynamicFormData.ValuesJson);
            var data = document.RootElement;
            if (request.FormDefinition?.Code == "ATTENDANCE-OVERTIME"
                && TryTaipeiDateTime(data, "startat", out var overtimeStart)
                && TryTaipeiDateTime(data, "endat", out var overtimeEnd)
                && overtimeEnd <= overtimeStart)
                return FormRequestEndpointHelpers.ValidationProblem("endAt", "結束時間必須晚於開始時間。");
            if (request.FormDefinition?.Code == "ATTENDANCE-TRAVEL"
                && DateOnly.TryParseExact(data.GetProperty("startdate").GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var tripStart)
                && DateOnly.TryParseExact(data.GetProperty("enddate").GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var tripEnd)
                && tripEnd < tripStart)
                return FormRequestEndpointHelpers.ValidationProblem("endDate", "結束日期不可早於開始日期。");
            if (request.FormDefinition?.Code == "ATTENDANCE-PUNCH-CORRECTION"
                && TryTaipeiDateTime(data, "occurredat", out var correctionTime)
                && correctionTime > DateTimeOffset.UtcNow)
                return FormRequestEndpointHelpers.ValidationProblem("occurredAt", "補登時間不可晚於目前時間。");
            return null;
        }

        var purchase = request.PurchaseRequest;
        if (purchase is null
            || string.IsNullOrWhiteSpace(purchase.Purpose)
            || purchase.RequiredDate is null
            || purchase.Items.Count == 0)
        {
            return FormRequestEndpointHelpers.ValidationProblem(
                "purchaseRequest",
                "用途、需求日期及至少一筆採購明細為必填。");
        }

        purchase.RecalculateTotal();
        return null;
    }

    private static async Task<Guid?> FindRootManagerIdAsync(
        Guid organizationUnitId,
        ApprovalFlowDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var currentId = organizationUnitId;
        while (true)
        {
            var current = await dbContext.OrganizationUnits
                .Where(x => x.Id == currentId)
                .Select(x => new { x.ParentId, x.ManagerId })
                .SingleAsync(cancellationToken);

            if (current.ParentId is null)
            {
                return current.ManagerId;
            }

            currentId = current.ParentId.Value;
        }
    }

    private static IResult ResubmissionHistoryProblem(string message) => Results.Problem(
        statusCode: StatusCodes.Status409Conflict, title: message,
        extensions: new Dictionary<string, object?> { ["code"] = "resubmission_history_incomplete" });

    private static IResult AccountNotProvisioned() =>
        Results.Problem(
            statusCode: StatusCodes.Status403Forbidden,
            title: "帳號尚未開通或已停用");

    private static bool TryTaipeiDateTime(JsonElement values, string key, out DateTimeOffset value)
    {
        value = default;
        return values.TryGetProperty(key, out var element)
            && DateTimeOffset.TryParse(element.GetString(), CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces, out value);
    }
}
