using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Application.Routing;

public sealed record WorkflowRouteCondition(
    string FieldKey,
    WorkflowConditionOperator Operator,
    string? ComparisonValue);

public sealed record WorkflowRouteStepDefinition(
    int Sequence,
    string Name,
    WorkflowAssigneeType AssigneeType,
    Guid? AssigneeUserId,
    IReadOnlyList<WorkflowRouteCondition> Conditions,
    Guid? WorkflowStepId = null);

public sealed record WorkflowRouteContext(
    Guid ApplicantId,
    Guid? DirectManagerId,
    Guid? DepartmentManagerId,
    Guid? RootOrganizationManagerId,
    IReadOnlyDictionary<string, object?> FieldValues,
    Func<Guid, Guid>? ResolveAssignee = null);

public sealed record ApprovalRouteStep(
    int Sequence,
    string Name,
    Guid ApproverId,
    Guid? WorkflowStepId = null);

public sealed record ApprovalRoute(IReadOnlyList<ApprovalRouteStep> Steps)
{
    public IReadOnlyList<Guid> ApproverIds => Steps.Select(x => x.ApproverId).ToList();
}
