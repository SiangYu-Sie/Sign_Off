using ApprovalFlow.Application.Routing;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

internal static class WorkflowCompatibilityChecks
{
    public static IResult? Problem(IEnumerable<string> source)
    {
        var errors = source.Distinct().ToArray();
        return errors.Length == 0 ? null : Results.ValidationProblem(
            new Dictionary<string, string[]> { ["compatibility"] = errors },
            statusCode: StatusCodes.Status422UnprocessableEntity,
            title: "表單與簽核流程不相容",
            extensions: new Dictionary<string, object?> { ["code"] = "workflow_incompatible" });
    }

    public static async Task<IResult?> ValidateFormAsync(FormVersion candidate, string formCode,
        ApprovalFlowDbContext db, CancellationToken cancellationToken)
    {
        var previous = await db.FormVersions.AsNoTracking().Include(x => x.Fields)
            .SingleOrDefaultAsync(x => x.FormDefinitionId == candidate.FormDefinitionId
                && x.Status == FormVersionStatus.Published, cancellationToken);
        var ids = candidate.WorkflowBindings.Where(x => x.IsSelectable || x.IsDefault)
            .Select(x => x.WorkflowDefinitionId).ToList();
        var definitions = await db.WorkflowDefinitions.AsNoTracking()
            .Include(x => x.Versions).ThenInclude(x => x.Steps).ThenInclude(x => x.Conditions)
            .Where(x => ids.Contains(x.Id)).ToListAsync(cancellationToken);
        var errors = new List<string>();
        foreach (var id in ids)
        {
            var workflow = definitions.SingleOrDefault(x => x.Id == id);
            var published = workflow?.Versions.SingleOrDefault(x => x.Status == WorkflowVersionStatus.Published);
            if (workflow is null || !workflow.IsActive || published is null
                || !string.Equals(workflow.FormType, formCode, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"流程「{workflow?.Name ?? id.ToString()}」已停用、尚未發布或不適用此表單，請調整草稿綁定。");
                continue;
            }
            errors.AddRange(WorkflowCompatibilityValidator.Validate(
                WorkflowCompatibilityValidator.Conditions(published), WorkflowCompatibilityValidator.Fields(candidate),
                candidate.Fields.ToList(), previous?.Fields.ToList())
                .Select(error => $"流程「{workflow.Name}」v{published.VersionNumber}：{error}"));
        }
        return Problem(errors);
    }

    public static async Task<IResult?> ValidateWorkflowAsync(WorkflowDefinition definition, WorkflowVersion candidate,
        ApprovalFlowDbContext db, CancellationToken cancellationToken)
    {
        var rules = WorkflowCompatibilityValidator.Conditions(candidate);
        var systemFields = WorkflowFieldCatalog.Get(definition.FormType);
        if (systemFields.Count > 0) return Problem(WorkflowCompatibilityValidator.Validate(rules, systemFields));

        // A new workflow version also applies to old drafts at their first submission.
        // Existing workflow instances already hold an immutable workflow version.
        var formCode = definition.FormType.Trim().ToUpperInvariant();
        var versions = await db.FormVersions.AsNoTracking().Include(x => x.Fields)
            .Where(x => x.FormDefinition.Code == formCode
                && (x.Status == FormVersionStatus.Published
                    || (x.Status == FormVersionStatus.Retired
                        && x.WorkflowBindings.Any(binding => binding.WorkflowDefinitionId == definition.Id
                            && (binding.IsSelectable || binding.IsDefault))
                        && db.FormRequests.Any(request => request.FormVersionId == x.Id
                            && (request.Status == FormRequestStatus.Draft || request.Status == FormRequestStatus.Returned)
                            && request.WorkflowInstance == null))))
            .ToListAsync(cancellationToken);
        if (versions.Count == 0) return Problem(["找不到適用的正式表單，請先發布表單。"]);
        var current = versions.SingleOrDefault(x => x.Status == FormVersionStatus.Published);
        return Problem(versions.SelectMany(form => WorkflowCompatibilityValidator.Validate(
            rules, WorkflowCompatibilityValidator.Fields(form), form.Fields.ToList(), current?.Fields.ToList())
            .Select(error => $"表單「{form.Name}」v{form.VersionNumber}：{error}")));
    }

    public static async Task<IResult?> ValidateDraftAsync(string formType, IReadOnlyList<WorkflowConditionRule> rules,
        ApprovalFlowDbContext db, CancellationToken cancellationToken)
    {
        var system = WorkflowFieldCatalog.Get(formType);
        if (system.Count > 0) return Problem(WorkflowCompatibilityValidator.Validate(rules, system));
        var code = formType.Trim().ToUpperInvariant();
        var form = await db.FormVersions.AsNoTracking().Include(x => x.Fields)
            .SingleOrDefaultAsync(x => x.FormDefinition.Code == code && x.FormDefinition.IsActive
                && x.Status == FormVersionStatus.Published, cancellationToken);
        return form is null ? Problem(["此表單尚未發布或已停用。"]) : Problem(
            WorkflowCompatibilityValidator.Validate(rules, WorkflowCompatibilityValidator.Fields(form), form.Fields.ToList()));
    }
}
