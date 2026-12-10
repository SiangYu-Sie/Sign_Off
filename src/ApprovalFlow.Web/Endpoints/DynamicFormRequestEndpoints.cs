using System.Text.Json;
using ApprovalFlow.Application.DynamicForms;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Concurrency;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class DynamicFormRequestEndpoints
{
    public static IEndpointRouteBuilder MapDynamicFormRequestEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/dynamic-requests")
            .RequireAuthorization();

        group.MapPost("/", async (
            SaveDynamicFormDraftRequest body,
            HttpContext httpContext,
            ApprovalFlowDbContext db,
            CancellationToken cancellationToken) =>
        {
            var user = await EndpointUserResolver.FindCurrentUserAsync(
                httpContext, db, cancellationToken);
            if (user is null) return AccountNotProvisioned();

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var formCode = await db.FormDefinitions.AsNoTracking().Where(x => x.Id == body.FormDefinitionId)
                .Select(x => x.Code).SingleOrDefaultAsync(cancellationToken);
            if (formCode is not null) await SchemaPublicationLock.AcquireAsync(db, formCode, cancellationToken);
            var definition = await LoadDefinition(db)
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == body.FormDefinitionId && x.IsActive,
                    cancellationToken);
            var version = definition?.Versions
                .Where(x => x.Status == FormVersionStatus.Published)
                .OrderByDescending(x => x.VersionNumber)
                .FirstOrDefault();
            if (definition is null || version is null)
                return FormRequestEndpointHelpers.ValidationProblem(
                    "formDefinitionId", "表單不存在或尚未發布。");

            if (body.FormVersionId is not null && body.FormVersionId != version.Id)
                return Results.Conflict(new { message = "表單已有新發布版本，請重新開啟表單後填寫。" });
            var validation = ValidateValues(body.Values, version.Fields, false);
            if (validation is not null) return validation;
            var workflowValidation = ValidateWorkflow(
                body.WorkflowDefinitionId, version);
            if (workflowValidation is not null) return workflowValidation;

            var now = DateTime.UtcNow;
            var request = new FormRequest(
                FormRequestEndpointHelpers.GenerateRequestNumber("DYN"),
                RequestType.Dynamic, user.Id, user.OrganizationUnitId, now);
            request.UseFormVersion(definition.Id, version.Id);
            request.SelectWorkflow(body.WorkflowDefinitionId);
            var data = new DynamicFormData(
                request.Id, JsonSerializer.Serialize(body.Values));
            db.FormRequests.Add(request);
            db.DynamicFormData.Add(data);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.Created(
                $"/api/dynamic-requests/{request.Id}",
                Map(request, data, definition, version));
        });

        group.MapGet("/{id:guid}", async (
            Guid id,
            HttpContext httpContext,
            ApprovalFlowDbContext db,
            CancellationToken cancellationToken) =>
        {
            var user = await EndpointUserResolver.FindCurrentUserAsync(
                httpContext, db, cancellationToken);
            if (user is null) return AccountNotProvisioned();

            var request = await LoadRequest(db).AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == id && x.RequestType == RequestType.Dynamic,
                    cancellationToken);
            if (request?.DynamicFormData is null
                || request.FormDefinition is null
                || request.FormVersion is null)
                return Results.NotFound();
            if (!await FormRequestEndpointHelpers.CanReadAsync(
                    request, user, httpContext, db, cancellationToken))
                return Results.Forbid();

            return Results.Ok(Map(
                request, request.DynamicFormData,
                request.FormDefinition, request.FormVersion));
        });

        group.MapPut("/{id:guid}", async (
            Guid id,
            SaveDynamicFormDraftRequest body,
            HttpRequest httpRequest,
            HttpContext httpContext,
            ApprovalFlowDbContext db,
            CancellationToken cancellationToken) =>
        {
            var user = await EndpointUserResolver.FindCurrentUserAsync(
                httpContext, db, cancellationToken);
            if (user is null) return AccountNotProvisioned();

            var request = await LoadRequest(db)
                .SingleOrDefaultAsync(
                    x => x.Id == id && x.RequestType == RequestType.Dynamic,
                    cancellationToken);
            if (request?.DynamicFormData is null
                || request.FormDefinition is null
                || request.FormVersion is null)
                return Results.NotFound();
            if (request.ApplicantId != user.Id) return Results.Forbid();
            if (!request.IsEditable)
                return Results.Conflict(new { message = "此申請目前不可編輯。" });
            var concurrency =
                FormRequestEndpointHelpers.ValidateIfMatch(httpRequest, request);
            if (concurrency is not null) return concurrency;
            if (body.FormDefinitionId != request.FormDefinitionId)
                return FormRequestEndpointHelpers.ValidationProblem(
                    "formDefinitionId", "草稿建立後不可變更表單類型。");
            if (body.FormVersionId is not null && body.FormVersionId != request.FormVersionId)
                return Results.Conflict(new { message = "草稿必須沿用建立時的表單版本。" });

            var validation = ValidateValues(
                body.Values, request.FormVersion.Fields, false);
            if (validation is not null) return validation;
            var workflowValidation = ValidateWorkflow(
                body.WorkflowDefinitionId, request.FormVersion);
            if (workflowValidation is not null) return workflowValidation;

            request.DynamicFormData.Update(JsonSerializer.Serialize(body.Values));
            request.SelectWorkflow(body.WorkflowDefinitionId);
            request.Touch(DateTime.UtcNow);
            await db.SaveChangesAsync(cancellationToken);
            return Results.Ok(Map(
                request, request.DynamicFormData,
                request.FormDefinition, request.FormVersion));
        });

        return endpoints;
    }

    internal static IResult? ValidateValues(
        IReadOnlyDictionary<string, object?>? values,
        IEnumerable<FormField> fieldSource,
        bool requireCompleted)
    {
        var errors = DynamicFormValueValidator.Validate(values, fieldSource, requireCompleted);
        return errors.Count == 0 ? null : Results.ValidationProblem(
            errors, statusCode: StatusCodes.Status422UnprocessableEntity);
    }

    private static IResult? ValidateWorkflow(
        Guid? workflowId,
        FormVersion version)
    {
        if (workflowId is null) return null;
        return version.WorkflowBindings.Any(x =>
                x.WorkflowDefinitionId == workflowId
                && x.IsSelectable
                && x.WorkflowDefinition.IsActive
                && x.WorkflowDefinition.Versions.Any(v =>
                    v.Status == WorkflowVersionStatus.Published))
            ? null
            : FormRequestEndpointHelpers.ValidationProblem(
                "workflowDefinitionId", "所選流程未綁定此表單或尚未發布。");
    }

    private static IQueryable<FormDefinition> LoadDefinition(ApprovalFlowDbContext db) =>
        db.FormDefinitions
            .Include(x => x.Versions).ThenInclude(x => x.Fields)
            .Include(x => x.Versions).ThenInclude(x => x.WorkflowBindings)
                .ThenInclude(x => x.WorkflowDefinition)
                    .ThenInclude(x => x.Versions);

    private static IQueryable<FormRequest> LoadRequest(ApprovalFlowDbContext db) =>
        db.FormRequests
            .Include(x => x.DynamicFormData)
            .Include(x => x.FormDefinition)
            .Include(x => x.FormVersion)
                .ThenInclude(x => x!.WorkflowBindings)
                    .ThenInclude(x => x.WorkflowDefinition)
                        .ThenInclude(x => x.Versions)
            .Include(x => x.FormVersion).ThenInclude(x => x!.Fields)
            .Include(x => x.Attachments);

    private static DynamicFormRequestResponse Map(
        FormRequest request,
        DynamicFormData data,
        FormDefinition definition,
        FormVersion version) =>
        new(
            request.Id, request.RequestNo, request.Status.ToString(),
            request.CurrentVersion, definition.Id, version.Id,
            definition.Code, version.Name, version.VersionNumber,
            request.SelectedWorkflowDefinitionId,
            JsonSerializer.Deserialize<Dictionary<string, object?>>(
                data.ValuesJson) ?? [],
            request.Attachments.Select(FormRequestEndpointHelpers.MapAttachment).ToList(),
            FormRequestEndpointHelpers.EncodeRowVersion(request), version.Description,
            version.Fields.OrderBy(x => x.Sequence).Select(FormDesignerEndpoints.MapField).ToList(),
            version.WorkflowBindings.Select(FormDesignerEndpoints.MapBinding).ToList());

    private static IResult AccountNotProvisioned() =>
        Results.Problem(
            statusCode: StatusCodes.Status403Forbidden,
            title: "目前登入者尚未建立員工資料。");
}
