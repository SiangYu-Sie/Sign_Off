using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

internal sealed record OffboardingInventory(UserProfile Source, List<ApprovalTask> Tasks,
    List<UserProfile> Reports, List<OrganizationUnit> Units, List<WorkflowStep> TemplateSteps,
    List<WorkflowInstance> Instances)
{
    public static async Task<OffboardingInventory?> LoadAsync(ApprovalFlowDbContext db, Guid id, CancellationToken token)
    {
        var source = await db.Users.SingleOrDefaultAsync(x => x.Id == id, token);
        if (source is null) return null;
        var tasks = await db.ApprovalTasks.Include(x => x.WorkflowInstance).ThenInclude(x => x.Request)
            .Where(x => x.AssigneeId == id && (x.Status == ApprovalTaskStatus.Pending || x.Status == ApprovalTaskStatus.Waiting))
            .ToListAsync(token);
        var reports = await db.Users.Where(x => x.ManagerId == id).ToListAsync(token);
        var units = await db.OrganizationUnits.Where(x => x.ManagerId == id).ToListAsync(token);
        var templates = await db.WorkflowSteps.Include(x => x.WorkflowVersion).ThenInclude(x => x.WorkflowDefinition)
            .Where(x => x.AssigneeType == WorkflowAssigneeType.SpecificUser && x.AssigneeUserId == id
                && x.WorkflowVersion.Status == WorkflowVersionStatus.Published && x.WorkflowVersion.WorkflowDefinition.IsActive)
            .ToListAsync(token);
        var instances = await db.WorkflowInstances.Include(x => x.Tasks)
            .Include(x => x.AssigneeHandoffs)
            .Include(x => x.WorkflowVersion).ThenInclude(x => x!.Steps).Include(x => x.Request)
            .Where(x => (x.Status == FormRequestStatus.InReview || x.Status == FormRequestStatus.Returned)
                && (x.OriginalDirectManagerId == id || x.OriginalDepartmentManagerId == id || x.OriginalRootManagerId == id
                    || x.Tasks.Any(task => task.AssigneeId == id)
                    || x.AssigneeHandoffs.Any(handoff => handoff.SuccessorUserId == id)
                    || (x.WorkflowVersion != null && x.WorkflowVersion.Steps.Any(step =>
                        step.AssigneeType == WorkflowAssigneeType.SpecificUser && step.AssigneeUserId == id))))
            .ToListAsync(token);
        instances = instances.Where(x => tasks.Any(task => task.WorkflowInstanceId == x.Id)
            || OriginalAssignees(x).Any(original => x.ResolveAssignee(original) == id)).ToList();
        return new(source, tasks, reports, units, templates, instances);
    }

    private static IEnumerable<Guid> OriginalAssignees(WorkflowInstance instance) =>
        new[] { instance.OriginalDirectManagerId, instance.OriginalDepartmentManagerId, instance.OriginalRootManagerId }
            .Where(x => x.HasValue).Select(x => x!.Value)
            .Concat(instance.Tasks.Where(x => x.DelegatedFromTaskId == null).Select(x => x.AssigneeId))
            .Concat(instance.WorkflowVersion?.Steps.Where(x => x.AssigneeType == WorkflowAssigneeType.SpecificUser
                && x.AssigneeUserId != null).Select(x => x.AssigneeUserId!.Value) ?? []);

    public bool HasInconsistentCases => Instances.Any(x => x.Request.Status != x.Status);

    public static bool CanHandOff(ApprovalTask task) => task.WorkflowInstance.Status == FormRequestStatus.InReview
        && task.WorkflowInstance.Request.Status == FormRequestStatus.InReview && task.Round == task.WorkflowInstance.CurrentRound;

    public string Hash()
    {
        var value = new
        {
            Source.Id, Source.RowVersion,
            tasks = Tasks.OrderBy(x => x.Id).Select(x => new { x.Id, x.RowVersion, x.WorkflowInstance.Status,
                requestStatus = x.WorkflowInstance.Request.Status, requestVersion = x.WorkflowInstance.Request.RowVersion,
                x.WorkflowInstance.CurrentRound }),
            reports = Reports.OrderBy(x => x.Id).Select(x => new { x.Id, x.RowVersion }),
            units = Units.OrderBy(x => x.Id).Select(x => new { x.Id, x.RowVersion }),
            templates = TemplateSteps.OrderBy(x => x.Id).Select(x => new { x.Id, x.WorkflowVersionId,
                version = x.WorkflowVersion.WorkflowDefinition.RowVersion }),
            instances = Instances.OrderBy(x => x.Id).Select(x => new { x.Id, x.Status, x.CurrentRound,
                x.OriginalDirectManagerId, x.OriginalDepartmentManagerId, x.OriginalRootManagerId,
                x.LastReturnedTaskId, x.LastSubmittedConditionHash,
                requestVersion = x.Request.RowVersion, requestStatus = x.Request.Status,
                handoffs = x.AssigneeHandoffs.OrderBy(h => h.Id).Select(h => new { h.Id, h.PreviousUserId, h.SuccessorUserId }),
                tasks = x.Tasks.OrderBy(task => task.Id).Select(task => new { task.Id, task.RowVersion }) })
        };
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
    }

    public OffboardingPreviewResponse Map() => new(Source.Id, Source.DisplayName, Source.IsActive,
        Convert.ToBase64String(Source.RowVersion), Hash(),
        Tasks.OrderBy(x => x.CreatedAtUtc).Select(x => new OffboardingTaskResponse(x.Id, x.WorkflowInstance.RequestId,
            x.WorkflowInstance.Request.RequestNo, x.WorkflowInstance.Request.ApplicantId, x.StepName,
            x.Status.ToString(), x.Round, CanHandOff(x))).ToList(),
        Reports.OrderBy(x => x.DisplayName).Select(x => new OffboardingReference(x.Id, $"{x.EmployeeNumber} {x.DisplayName}")).ToList(),
        Units.OrderBy(x => x.Code).Select(x => new OffboardingReference(x.Id, $"{x.Code} {x.Name}")).ToList(),
        TemplateSteps.Select(x => x.WorkflowVersion.WorkflowDefinition).DistinctBy(x => x.Id)
            .Select(x => new OffboardingReference(x.Id, x.Name)).ToList(),
        Instances.Select(x => new OffboardingReference(x.Id, $"{x.Request.RequestNo} · {x.WorkflowName}", x.Request.ApplicantId)).ToList(),
        HasInconsistentCases);
}
