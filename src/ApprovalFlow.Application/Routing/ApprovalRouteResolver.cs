using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Application.Routing;

public sealed class ApprovalRouteResolver
{
    private readonly WorkflowConditionEvaluator _conditionEvaluator = new();

    public ApprovalRoute Resolve(
        IEnumerable<WorkflowRouteStepDefinition> definitions,
        WorkflowRouteContext context)
    {
        var result = new List<ApprovalRouteStep>();
        var usedApprovers = new HashSet<Guid>();

        foreach (var definition in definitions.OrderBy(x => x.Sequence))
        {
            if (!definition.Conditions.All(condition =>
                    _conditionEvaluator.Evaluate(condition, context.FieldValues)))
            {
                continue;
            }

            var approverId = ResolveApprover(definition, context);
            if (approverId is null)
            {
                throw new DomainException(
                    $"流程關卡「{definition.Name}」找不到可用的簽核人。");
            }

            if (approverId == context.ApplicantId || !usedApprovers.Add(approverId.Value))
            {
                continue;
            }

            // Preserve distinct original steps after an explicit administrative handoff.
            // A successor holding another role still completes each originally distinct step.
            if (context.ResolveAssignee is not null) approverId = context.ResolveAssignee(approverId.Value);
            if (approverId == context.ApplicantId)
                throw new DomainException("交接後的簽核人不可為申請人，請聯絡管理員確認。");

            result.Add(new ApprovalRouteStep(
                result.Count + 1,
                definition.Name,
                approverId.Value,
                definition.WorkflowStepId));
        }

        return new ApprovalRoute(result);
    }

    private static Guid? ResolveApprover(
        WorkflowRouteStepDefinition definition,
        WorkflowRouteContext context) =>
        definition.AssigneeType switch
        {
            WorkflowAssigneeType.DirectManager => context.DirectManagerId,
            WorkflowAssigneeType.DepartmentManager => context.DepartmentManagerId,
            WorkflowAssigneeType.RootOrganizationManager =>
                context.RootOrganizationManagerId,
            WorkflowAssigneeType.SpecificUser => definition.AssigneeUserId,
            _ => null
        };
}
