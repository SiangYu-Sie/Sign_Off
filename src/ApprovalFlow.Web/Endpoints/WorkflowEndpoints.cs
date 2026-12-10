using ApprovalFlow.Application.Routing;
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

public static class WorkflowEndpoints
{
    public static IEndpointRouteBuilder MapWorkflowEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/workflows/available", async (
            string? formType,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(formType))
            {
                return Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["formType"] = ["請指定表單類型 formType。"]
                    },
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var definitions = await LoadDefinitions(dbContext)
                .AsNoTracking()
                .Where(x => x.FormType == formType && x.IsActive
                    && (x.IsDefault || x.IsSelectable))
                .OrderByDescending(x => x.IsDefault)
                .ThenBy(x => x.Name)
                .ToListAsync(cancellationToken);

            var result = definitions
                .Select(x => new
                {
                    Definition = x,
                    Version = x.Versions
                        .Where(v => v.Status == WorkflowVersionStatus.Published)
                        .OrderByDescending(v => v.VersionNumber)
                        .FirstOrDefault()
                })
                .Where(x => x.Version is not null)
                .Select(x => MapAvailable(x.Definition, x.Version!))
                .ToList();
            return Results.Ok(result);
        }).RequireAuthorization();

        var admin = endpoints.MapGroup("/api/admin/workflows")
            .RequireAuthorization(AuthorizationPolicies.Administrator);

        admin.MapGet("/", async (
            string? formType,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var query = LoadDefinitions(dbContext).AsNoTracking();
            if (!string.IsNullOrWhiteSpace(formType))
            {
                query = query.Where(x => x.FormType == formType.Trim());
            }

            var definitions = await query
                .OrderBy(x => x.FormType)
                .ThenBy(x => x.Name)
                .ToListAsync(cancellationToken);
            return Results.Ok(definitions.Select(MapDefinition).ToList());
        });

        admin.MapGet("/fields", async (
            string? formType,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(formType))
            {
                return Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["formType"] = ["請指定表單類型 formType。"]
                    },
                    statusCode: StatusCodes.Status400BadRequest);
            }

            return Results.Ok((await GetFieldsAsync(
                    formType, dbContext, cancellationToken))
                .Select(x => new WorkflowFieldResponse(
                    x.Key,
                    x.DisplayName,
                    x.DataType,
                    x.Operators)));
        });

        admin.MapPost("/", async (
            CreateWorkflowRequest body,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(body.Code)
                || string.IsNullOrWhiteSpace(body.Name)
                || string.IsNullOrWhiteSpace(body.FormType))
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "workflow",
                    "流程代碼、名稱與表單類型皆為必填。");
            }

            var normalizedCode = body.Code.Trim().ToUpperInvariant();
            if (await dbContext.WorkflowDefinitions.AnyAsync(
                    x => x.Code == normalizedCode,
                    cancellationToken))
            {
                return Results.Conflict(new { message = "流程代碼已存在。" });
            }

            var validation = await ValidateSteps(
                body.FormType,
                body.Steps,
                dbContext,
                cancellationToken);
            if (validation is not null)
            {
                return validation;
            }

            try
            {
                var now = DateTime.UtcNow;
                var definition = new WorkflowDefinition(
                    body.Code,
                    body.Name,
                    body.FormType,
                    body.Description,
                    body.IsDefault,
                    body.IsSelectable,
                    now);
                var version = AddVersion(definition, 1, body.Steps, now);
                dbContext.WorkflowDefinitions.Add(definition);
                dbContext.WorkflowVersions.Add(version);
                await AuditLogWriter.AddAsync(
                    dbContext,
                    httpContext,
                    "WorkflowDefinition.Created",
                    nameof(WorkflowDefinition),
                    definition.Id.ToString(),
                    new { definition.Code, definition.Name, definition.FormType },
                    now,
                    cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
                return Results.Created(
                    $"/api/admin/workflows/{definition.Id}",
                    MapDefinition(definition));
            }
            catch (DomainException exception)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "workflow",
                    exception.Message);
            }
        });

        admin.MapPost("/{id:guid}/versions", async (
            Guid id,
            CreateWorkflowVersionRequest body,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var definition = await LoadDefinitions(dbContext)
                .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (definition is null)
            {
                return Results.NotFound();
            }
            var concurrency = ConcurrencyResponses.ValidateVersion(httpContext.Request, definition.RowVersion);
            if (concurrency is not null) return concurrency;

            var validation = await ValidateSteps(
                definition.FormType,
                body.Steps,
                dbContext,
                cancellationToken);
            if (validation is not null)
            {
                return validation;
            }

            try
            {
                var now = DateTime.UtcNow;
                await using var transaction = await DefinitionMutation.BeginAsync(dbContext, definition, cancellationToken);
                definition.Update(
                    body.Name,
                    body.Description,
                    body.IsDefault,
                    body.IsSelectable,
                    now);
                var nextNumber = definition.Versions.Count == 0
                    ? 1
                    : definition.Versions.Max(x => x.VersionNumber) + 1;
                var version = AddVersion(definition, nextNumber, body.Steps, now);
                dbContext.WorkflowVersions.Add(version);
                await AuditLogWriter.AddAsync(
                    dbContext,
                    httpContext,
                    "WorkflowVersion.Created",
                    nameof(WorkflowVersion),
                    version.Id.ToString(),
                    new { definition.Id, version.VersionNumber },
                    now,
                    cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return Results.Created(
                    $"/api/admin/workflows/{id}/versions/{version.Id}",
                    MapVersion(version, definition.RowVersion));
            }
            catch (DomainException exception)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "workflow",
                    exception.Message);
            }
        });

        admin.MapPost("/{id:guid}/versions/{versionId:guid}/publish", async (
            Guid id,
            Guid versionId,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var definition = await LoadDefinitions(dbContext)
                .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            var version = definition?.Versions.SingleOrDefault(x => x.Id == versionId);
            if (definition is null || version is null)
            {
                return Results.NotFound();
            }
            var concurrency = ConcurrencyResponses.ValidateVersion(httpContext.Request, definition.RowVersion);
            if (concurrency is not null) return concurrency;

            try
            {
                var now = DateTime.UtcNow;
                await using var transaction = await DefinitionMutation.BeginAsync(dbContext, definition, cancellationToken);
                if (version.Status != WorkflowVersionStatus.Draft)
                    throw new DomainException("Only a draft version can be published.");
                var specificUsers = version.Steps.Where(x => x.AssigneeType == WorkflowAssigneeType.SpecificUser)
                    .Select(x => x.AssigneeUserId).Distinct().ToList();
                if (await dbContext.Users.CountAsync(x => specificUsers.Contains(x.Id)
                    && x.IsActive && !x.PersonnelReviewRequired, cancellationToken) != specificUsers.Count)
                    return FormRequestEndpointHelpers.ValidationProblem("assigneeUserId",
                        "指定簽核人不存在、已停用或人員資料待確認，請修訂草稿後再發布。");
                var compatibility = await WorkflowCompatibilityChecks.ValidateWorkflowAsync(
                    definition, version, dbContext, cancellationToken);
                if (compatibility is not null) return compatibility;
                foreach (var published in definition.Versions.Where(
                             x => x.Status == WorkflowVersionStatus.Published))
                {
                    published.Retire();
                }
                await dbContext.SaveChangesAsync(cancellationToken);
                version.Publish(now);
                definition.Enable(now);

                if (definition.IsDefault)
                {
                    var otherDefaults = await dbContext.WorkflowDefinitions
                        .Where(x =>
                            x.Id != definition.Id
                            && x.FormType == definition.FormType
                            && x.IsDefault)
                        .ToListAsync(cancellationToken);
                    foreach (var other in otherDefaults)
                    {
                        other.Update(
                            other.Name,
                            other.Description,
                            false,
                            other.IsSelectable,
                            now);
                    }
                }

                await AuditLogWriter.AddAsync(
                    dbContext,
                    httpContext,
                    "WorkflowVersion.Published",
                    nameof(WorkflowVersion),
                    version.Id.ToString(),
                    new
                    {
                        definition.Id,
                        definition.FormType,
                        version.VersionNumber
                    },
                    now,
                    cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return Results.Ok(MapDefinition(definition));
            }
            catch (DomainException exception)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "workflow",
                    exception.Message);
            }
        });

        admin.MapPost("/{id:guid}/disable", async (
            Guid id,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var definition = await dbContext.WorkflowDefinitions
                .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (definition is null)
            {
                return Results.NotFound();
            }
            var concurrency = ConcurrencyResponses.ValidateVersion(httpContext.Request, definition.RowVersion);
            if (concurrency is not null) return concurrency;

            var now = DateTime.UtcNow;
            await using var transaction = await DefinitionMutation.BeginAsync(dbContext, definition, cancellationToken);
            definition.Disable(now);
            await AuditLogWriter.AddAsync(
                dbContext,
                httpContext,
                "WorkflowDefinition.Disabled",
                nameof(WorkflowDefinition),
                definition.Id.ToString(),
                new { definition.Code, definition.FormType },
                now,
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.NoContent();
        });

        return endpoints;
    }

    private static IQueryable<WorkflowDefinition> LoadDefinitions(
        ApprovalFlowDbContext dbContext) =>
        dbContext.WorkflowDefinitions
            .Include(x => x.Versions)
                .ThenInclude(x => x.Steps)
                    .ThenInclude(x => x.Conditions)
            .Include(x => x.Versions)
                .ThenInclude(x => x.Steps)
                    .ThenInclude(x => x.AssigneeUser);

    private static WorkflowVersion AddVersion(
        WorkflowDefinition definition,
        int versionNumber,
        IReadOnlyList<WorkflowStepInput> inputs,
        DateTime createdAtUtc)
    {
        var version = new WorkflowVersion(definition.Id, versionNumber, createdAtUtc);
        definition.Versions.Add(version);
        for (var index = 0; index < inputs.Count; index++)
        {
            var input = inputs[index];
            var assigneeType = Enum.Parse<WorkflowAssigneeType>(
                input.AssigneeType,
                true);
            var step = new WorkflowStep(
                version.Id,
                index + 1,
                input.Name,
                assigneeType,
                input.AssigneeUserId);
            version.Steps.Add(step);
            foreach (var conditionInput in input.Conditions ?? [])
            {
                var condition = new WorkflowCondition(
                    step.Id,
                    conditionInput.FieldKey,
                    Enum.Parse<WorkflowConditionOperator>(
                        conditionInput.Operator,
                        true),
                    conditionInput.ComparisonValue);
                step.Conditions.Add(condition);
            }
        }

        return version;
    }

    private static async Task<IResult?> ValidateSteps(
        string formType,
        IReadOnlyList<WorkflowStepInput> steps,
        ApprovalFlowDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (steps.Count == 0)
        {
            return FormRequestEndpointHelpers.ValidationProblem(
                "steps",
                "流程至少需要一個簽核關卡。");
        }

        var specificUsers = new HashSet<Guid>();
        var rules = new List<WorkflowConditionRule>();
        foreach (var step in steps)
        {
            if (!Enum.TryParse<WorkflowAssigneeType>(
                    step.AssigneeType,
                    true,
                    out var assigneeType) || !Enum.IsDefined(assigneeType))
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "assigneeType",
                    $"不支援的簽核人規則：{step.AssigneeType}。");
            }

            if (assigneeType == WorkflowAssigneeType.SpecificUser)
            {
                if (step.AssigneeUserId is null)
                {
                    return FormRequestEndpointHelpers.ValidationProblem(
                        "assigneeUserId",
                        "指定同仁關卡必須選擇簽核人。");
                }
                specificUsers.Add(step.AssigneeUserId.Value);
            }

            foreach (var condition in step.Conditions ?? [])
            {
                if (!Enum.TryParse<WorkflowConditionOperator>(
                        condition.Operator,
                        true,
                        out var conditionOperator) || !Enum.IsDefined(conditionOperator))
                {
                    return FormRequestEndpointHelpers.ValidationProblem(
                        "operator",
                        $"不支援的條件運算子：{condition.Operator}。");
                }
                rules.Add(new WorkflowConditionRule(step.Name, condition.FieldKey, conditionOperator, condition.ComparisonValue));
            }
        }

        if (specificUsers.Count > 0)
        {
            var activeCount = await dbContext.Users.CountAsync(
                x => specificUsers.Contains(x.Id) && x.IsActive && !x.PersonnelReviewRequired,
                cancellationToken);
            if (activeCount != specificUsers.Count)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "assigneeUserId",
                    "指定簽核人不存在或已停用。");
            }
        }

        return await WorkflowCompatibilityChecks.ValidateDraftAsync(formType, rules, dbContext, cancellationToken);
    }

    private static async Task<IReadOnlyList<WorkflowFieldDefinition>> GetFieldsAsync(
        string formType,
        ApprovalFlowDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var systemFields = WorkflowFieldCatalog.Get(formType);
        if (systemFields.Count > 0) return systemFields;

        var fields = await dbContext.FormDefinitions
            .AsNoTracking()
            .Where(x => x.Code == formType.Trim().ToUpper() && x.IsActive)
            .SelectMany(x => x.Versions
                .Where(v => v.Status == FormVersionStatus.Published)
                .OrderByDescending(v => v.VersionNumber)
                .Take(1)
                .SelectMany(v => v.Fields.Where(f => f.IsWorkflowReadable)))
            .OrderBy(x => x.Sequence)
            .Select(x => new { x.Key, x.Label, x.FieldType })
            .ToListAsync(cancellationToken);
        return fields.Select(x => WorkflowFieldCatalog.FromDynamicField(
            x.Key, x.Label, x.FieldType.ToString())).ToList();
    }

    private static WorkflowDefinitionResponse MapDefinition(
        WorkflowDefinition definition) =>
        new(
            definition.Id,
            definition.Code,
            definition.Name,
            definition.FormType,
            definition.Description,
            definition.IsDefault,
            definition.IsSelectable,
            definition.IsActive,
            definition.Versions
                .OrderByDescending(x => x.VersionNumber)
                .Select(x => MapVersion(x, definition.RowVersion))
                .ToList(), Convert.ToBase64String(definition.RowVersion));

    private static WorkflowVersionResponse MapVersion(WorkflowVersion version, byte[] definitionRowVersion) =>
        new(
            version.Id,
            version.VersionNumber,
            version.Status.ToString(),
            version.CreatedAtUtc,
            version.PublishedAtUtc,
            version.Steps
                .OrderBy(x => x.Sequence)
                .Select(x => new WorkflowStepResponse(
                    x.Id,
                    x.Sequence,
                    x.Name,
                    x.AssigneeType.ToString(),
                    x.AssigneeUserId,
                    x.AssigneeUser?.DisplayName,
                    x.Conditions.Select(c => new WorkflowConditionResponse(
                        c.Id,
                        c.FieldKey,
                        c.Operator.ToString(),
                        c.ComparisonValue)).ToList()))
                .ToList(), Convert.ToBase64String(definitionRowVersion));

    private static AvailableWorkflowResponse MapAvailable(
        WorkflowDefinition definition,
        WorkflowVersion version) =>
        new(
            definition.Id,
            definition.Code,
            definition.Name,
            definition.FormType,
            definition.Description,
            definition.IsDefault,
            version.VersionNumber,
            version.Steps.OrderBy(x => x.Sequence)
                .Select(x => new AvailableWorkflowStepResponse(
                    x.Sequence,
                    x.Name,
                    x.AssigneeType.ToString(),
                    SummarizeConditions(definition.FormType, x.Conditions)))
                .ToList());

    private static string? SummarizeConditions(
        string formType,
        IEnumerable<WorkflowCondition> conditions)
    {
        var fields = WorkflowFieldCatalog.Get(formType)
            .ToDictionary(x => x.Key, x => x.DisplayName);
        var parts = conditions.Select(x =>
        {
            fields.TryGetValue(x.FieldKey, out var displayName);
            return $"{displayName ?? x.FieldKey} {OperatorLabel(x.Operator)} {x.ComparisonValue}".Trim();
        }).ToList();
        return parts.Count == 0 ? null : string.Join(" 且 ", parts);
    }

    private static string OperatorLabel(WorkflowConditionOperator @operator) =>
        @operator switch
        {
            WorkflowConditionOperator.Equals => "=",
            WorkflowConditionOperator.NotEquals => "≠",
            WorkflowConditionOperator.GreaterThan => ">",
            WorkflowConditionOperator.GreaterThanOrEqual => "≥",
            WorkflowConditionOperator.LessThan => "<",
            WorkflowConditionOperator.LessThanOrEqual => "≤",
            WorkflowConditionOperator.Contains => "包含",
            WorkflowConditionOperator.IsEmpty => "為空",
            WorkflowConditionOperator.IsNotEmpty => "不為空",
            _ => @operator.ToString()
        };
}
