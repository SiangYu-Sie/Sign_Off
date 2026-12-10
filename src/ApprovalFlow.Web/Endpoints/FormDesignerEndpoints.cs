using System.Text.Json;
using System.Text.RegularExpressions;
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

public static partial class FormDesignerEndpoints
{
    public static IEndpointRouteBuilder MapFormDesignerEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/forms/available", async (
            ApprovalFlowDbContext db,
            CancellationToken cancellationToken) =>
        {
            var forms = await LoadForms(db).AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .ToListAsync(cancellationToken);

            return Results.Ok(forms.Select(MapAvailable)
                .Where(x => x is not null)
                .Cast<AvailableFormResponse>()
                .ToList());
        }).RequireAuthorization();

        var admin = endpoints.MapGroup("/api/admin/forms")
            .RequireAuthorization(AuthorizationPolicies.Administrator);

        admin.MapGet("/", async (
            ApprovalFlowDbContext db,
            CancellationToken cancellationToken) =>
            Results.Ok((await LoadForms(db).AsNoTracking()
                    .OrderBy(x => x.Name)
                    .ToListAsync(cancellationToken))
                .Select(MapDefinition)
                .ToList()));

        admin.MapPost("/", async (
            CreateFormDefinitionRequest body,
            HttpContext httpContext,
            ApprovalFlowDbContext db,
            CancellationToken cancellationToken) =>
        {
            var validation = await ValidateInputAsync(
                body.Code, body.Fields, body.WorkflowDefinitionIds,
                body.DefaultWorkflowDefinitionId, null, db, cancellationToken);
            if (validation is not null) return validation;

            try
            {
                var now = DateTime.UtcNow;
                var definition = new FormDefinition(
                    body.Code, body.Name, body.Description, now);
                var version = AddVersion(definition, 1, body.Name, body.Description, body.Fields, now);
                await AddBindingsAsync(
                    version, body.WorkflowDefinitionIds,
                    body.DefaultWorkflowDefinitionId, db, cancellationToken);
                db.FormDefinitions.Add(definition);
                db.FormVersions.Add(version);
                await AuditLogWriter.AddAsync(
                    db, httpContext, "FormDefinition.Created",
                    nameof(FormDefinition), definition.Id.ToString(),
                    new { definition.Code, definition.Name }, now, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                return Results.Created(
                    $"/api/admin/forms/{definition.Id}",
                    MapDefinition(definition));
            }
            catch (DomainException exception)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "form", exception.Message);
            }
        });

        admin.MapPost("/{id:guid}/versions", async (
            Guid id,
            CreateFormVersionRequest body,
            HttpContext httpContext,
            ApprovalFlowDbContext db,
            CancellationToken cancellationToken) =>
        {
            var definition = await LoadForms(db)
                .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (definition is null) return Results.NotFound();
            var concurrency = ConcurrencyResponses.ValidateVersion(httpContext.Request, definition.RowVersion);
            if (concurrency is not null) return concurrency;

            var validation = await ValidateInputAsync(
                definition.Code, body.Fields, body.WorkflowDefinitionIds,
                body.DefaultWorkflowDefinitionId, id, db, cancellationToken);
            if (validation is not null) return validation;

            try
            {
                var now = DateTime.UtcNow;
                await using var transaction = await DefinitionMutation.BeginAsync(db, definition, cancellationToken);
                var versionNumber = definition.Versions.Count == 0
                    ? 1 : definition.Versions.Max(x => x.VersionNumber) + 1;
                var version = AddVersion(
                    definition, versionNumber, body.Name, body.Description, body.Fields, now);
                await AddBindingsAsync(
                    version, body.WorkflowDefinitionIds,
                    body.DefaultWorkflowDefinitionId, db, cancellationToken);
                db.FormVersions.Add(version);
                await AuditLogWriter.AddAsync(
                    db, httpContext, "FormVersion.Created",
                    nameof(FormVersion), version.Id.ToString(),
                    new { definition.Id, version.VersionNumber },
                    now, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return Results.Created(
                    $"/api/admin/forms/{id}/versions/{version.Id}",
                    MapVersion(version, definition.RowVersion));
            }
            catch (DomainException exception)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "form", exception.Message);
            }
        });

        admin.MapPost("/{id:guid}/versions/{versionId:guid}/publish", async (
            Guid id,
            Guid versionId,
            HttpContext httpContext,
            ApprovalFlowDbContext db,
            CancellationToken cancellationToken) =>
        {
            var definition = await LoadForms(db)
                .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            var version = definition?.Versions.SingleOrDefault(x => x.Id == versionId);
            if (definition is null || version is null) return Results.NotFound();
            var concurrency = ConcurrencyResponses.ValidateVersion(httpContext.Request, definition.RowVersion);
            if (concurrency is not null) return concurrency;

            try
            {
                var now = DateTime.UtcNow;
                await using var transaction = await DefinitionMutation.BeginAsync(db, definition, cancellationToken);
                if (version.Status != FormVersionStatus.Draft)
                    throw new DomainException("Only a draft version can be published.");
                var compatibility = await WorkflowCompatibilityChecks.ValidateFormAsync(
                    version, definition.Code, db, cancellationToken);
                if (compatibility is not null) return compatibility;
                foreach (var published in definition.Versions.Where(
                             x => x.Status == FormVersionStatus.Published))
                    published.Retire();
                await db.SaveChangesAsync(cancellationToken);
                version.Publish(now);
                definition.ApplyPublishedVersion(version, now);
                await AuditLogWriter.AddAsync(
                    db, httpContext, "FormVersion.Published",
                    nameof(FormVersion), version.Id.ToString(),
                    new { definition.Id, version.VersionNumber },
                    now, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return Results.Ok(MapDefinition(definition));
            }
            catch (DomainException exception)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "form", exception.Message);
            }
        });

        admin.MapPost("/{id:guid}/disable", async (
            Guid id,
            HttpContext httpContext,
            ApprovalFlowDbContext db,
            CancellationToken cancellationToken) =>
        {
            var definition = await db.FormDefinitions
                .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (definition is null) return Results.NotFound();
            var concurrency = ConcurrencyResponses.ValidateVersion(httpContext.Request, definition.RowVersion);
            if (concurrency is not null) return concurrency;
            var now = DateTime.UtcNow;
            await using var transaction = await DefinitionMutation.BeginAsync(db, definition, cancellationToken);
            definition.Disable(now);
            await AuditLogWriter.AddAsync(
                db, httpContext, "FormDefinition.Disabled",
                nameof(FormDefinition), definition.Id.ToString(),
                new { definition.Code }, now, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.NoContent();
        });

        return endpoints;
    }

    private static IQueryable<FormDefinition> LoadForms(ApprovalFlowDbContext db) =>
        db.FormDefinitions
            .Include(x => x.Versions).ThenInclude(x => x.Fields)
            .Include(x => x.Versions).ThenInclude(x => x.WorkflowBindings)
                .ThenInclude(x => x.WorkflowDefinition)
                    .ThenInclude(x => x.Versions);

    private static async Task<IResult?> ValidateInputAsync(
        string code,
        IReadOnlyList<FormFieldInput> fields,
        IReadOnlyList<Guid>? workflowIds,
        Guid? defaultWorkflowId,
        Guid? existingDefinitionId,
        ApprovalFlowDbContext db,
        CancellationToken cancellationToken)
    {
        var normalizedCode = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || !CodePattern().IsMatch(normalizedCode))
            return FormRequestEndpointHelpers.ValidationProblem(
                "code", "表單代碼只能使用英文字母、數字與連字號。");
        if (normalizedCode is "LEAVE" or "PURCHASE" or "DYNAMIC")
            return FormRequestEndpointHelpers.ValidationProblem(
                "code", "此表單代碼為系統保留字。");
        if (await db.FormDefinitions.AnyAsync(
                x => x.Code == normalizedCode && x.Id != existingDefinitionId,
                cancellationToken))
            return Results.Conflict(new { message = "表單代碼已存在。" });
        if (fields.Count == 0)
            return FormRequestEndpointHelpers.ValidationProblem(
                "fields", "表單至少需要一個欄位。");

        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in fields)
        {
            if (!KeyPattern().IsMatch(field.Key) || !keys.Add(field.Key))
                return FormRequestEndpointHelpers.ValidationProblem(
                    "fields", "欄位鍵值需唯一，並以英文字母開頭，只能使用英數字與底線。");
            if (!Enum.TryParse<FormFieldType>(field.FieldType, true, out var type) || !Enum.IsDefined(type))
                return FormRequestEndpointHelpers.ValidationProblem(
                    "fieldType", $"不支援的欄位類型：{field.FieldType}");
            if (type == FormFieldType.SingleChoice
                && (field.Options is null || field.Options.Count < 2
                    || field.Options.Any(string.IsNullOrWhiteSpace)
                    || field.Options.Distinct(StringComparer.Ordinal).Count() != field.Options.Count))
                return FormRequestEndpointHelpers.ValidationProblem(
                    "options", "單選欄位至少需要兩個不同且非空白的選項。");
        }

        var ids = (workflowIds ?? []).Distinct().ToList();
        if (defaultWorkflowId is not null && !ids.Contains(defaultWorkflowId.Value))
            return FormRequestEndpointHelpers.ValidationProblem(
                "defaultWorkflowDefinitionId", "預設流程必須包含在可用流程中。");
        if (ids.Count > 0)
        {
            var validCount = await db.WorkflowDefinitions.CountAsync(
                x => ids.Contains(x.Id)
                    && x.FormType == normalizedCode
                    && x.IsActive
                    && x.Versions.Any(v => v.Status == WorkflowVersionStatus.Published),
                cancellationToken);
            if (validCount != ids.Count)
                return FormRequestEndpointHelpers.ValidationProblem(
                    "workflowDefinitionIds", "流程必須適用此表單且已有發布版本。");
        }

        return null;
    }

    private static FormVersion AddVersion(
        FormDefinition definition,
        int versionNumber,
        string name,
        string? description,
        IReadOnlyList<FormFieldInput> fields,
        DateTime createdAtUtc)
    {
        var version = new FormVersion(definition.Id, versionNumber, createdAtUtc, name, description);
        definition.Versions.Add(version);
        for (var index = 0; index < fields.Count; index++)
        {
            var input = fields[index];
            version.Fields.Add(new FormField(
                version.Id, index + 1, input.Key, input.Label,
                Enum.Parse<FormFieldType>(input.FieldType, true),
                input.IsRequired, input.IsWorkflowReadable, input.HelpText,
                input.Options is null ? null : JsonSerializer.Serialize(input.Options)));
        }
        return version;
    }

    private static async Task AddBindingsAsync(
        FormVersion version,
        IReadOnlyList<Guid>? workflowIds,
        Guid? defaultWorkflowId,
        ApprovalFlowDbContext db,
        CancellationToken cancellationToken)
    {
        var ids = (workflowIds ?? []).Distinct().ToList();
        var workflows = await db.WorkflowDefinitions.Include(x => x.Versions)
            .Where(x => ids.Contains(x.Id)).ToListAsync(cancellationToken);
        foreach (var workflow in workflows)
            version.WorkflowBindings.Add(new FormWorkflowBinding(
                version, workflow, workflow.Id == defaultWorkflowId, true));
    }

    private static FormDefinitionResponse MapDefinition(FormDefinition definition) =>
        new(
            definition.Id, definition.Code, definition.Name,
            definition.Description, definition.IsActive,
            definition.Versions.OrderByDescending(x => x.VersionNumber)
                .Select(x => MapVersion(x, definition.RowVersion)).ToList(),
            (definition.Versions.OrderByDescending(x => x.Status == FormVersionStatus.Published)
                .ThenByDescending(x => x.VersionNumber).FirstOrDefault()?.WorkflowBindings ?? [])
                .Select(MapBinding).ToList(), Convert.ToBase64String(definition.RowVersion));

    private static AvailableFormResponse? MapAvailable(FormDefinition definition)
    {
        var version = definition.Versions
            .Where(x => x.Status == FormVersionStatus.Published)
            .OrderByDescending(x => x.VersionNumber)
            .FirstOrDefault();
        return version is null ? null : new AvailableFormResponse(
            definition.Id, definition.Code, version.Name,
            version.Description, version.VersionNumber, version.Id,
            version.Fields.OrderBy(x => x.Sequence).Select(MapField).ToList(),
            version.WorkflowBindings.Select(MapBinding).ToList());
    }

    private static FormVersionResponse MapVersion(FormVersion version, byte[] definitionRowVersion) =>
        new(
            version.Id, version.VersionNumber, version.Status.ToString(),
            version.CreatedAtUtc, version.PublishedAtUtc,
            version.Fields.OrderBy(x => x.Sequence).Select(MapField).ToList(),
            version.Name, version.Description, version.WorkflowBindings.Select(MapBinding).ToList(),
            Convert.ToBase64String(definitionRowVersion));

    internal static FormFieldResponse MapField(FormField field) =>
        new(
            field.Id, field.Sequence, field.Key, field.Label,
            field.FieldType.ToString(), field.IsRequired,
            field.IsWorkflowReadable, field.HelpText,
            string.IsNullOrWhiteSpace(field.OptionsJson)
                ? [] : JsonSerializer.Deserialize<List<string>>(field.OptionsJson) ?? []);

    internal static FormWorkflowBindingResponse MapBinding(FormWorkflowBinding binding) =>
        new(
            binding.WorkflowDefinitionId, binding.WorkflowName,
            binding.IsDefault, binding.IsSelectable, binding.WorkflowDefinition.IsActive
                && binding.WorkflowDefinition.Versions.Any(v => v.Status == WorkflowVersionStatus.Published));

    [GeneratedRegex("^[A-Z][A-Z0-9-]{1,39}$")]
    private static partial Regex CodePattern();

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_]{0,59}$")]
    private static partial Regex KeyPattern();
}
