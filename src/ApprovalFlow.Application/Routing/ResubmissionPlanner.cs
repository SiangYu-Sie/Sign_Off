using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Application.Routing;

public sealed record ResubmissionPlan(IReadOnlyList<ApprovalRouteStep> Steps,
    ApprovalTask ReturnedTask, bool RestartedForConditionChange);

public static class ResubmissionPlanner
{
    public static ResubmissionPlan Plan(WorkflowInstance workflow, WorkflowVersion version,
        IReadOnlyList<ApprovalRouteStep> route, string conditionHash)
    {
        if (workflow.Status != FormRequestStatus.Returned || !workflow.ApproverSnapshotCaptured
            || workflow.LastSubmittedConditionHash is null || workflow.WorkflowVersionId != version.Id)
            throw new DomainException("此案件的原指派或條件快照不完整，請聯絡管理員確認後再重送。");
        var tasks = workflow.Tasks.ToDictionary(x => x.Id);
        if (workflow.LastReturnedTaskId is not { } returnedId || !tasks.TryGetValue(returnedId, out var returned)
            || returned.WorkflowInstanceId != workflow.Id || returned.Round != workflow.CurrentRound
            || returned.Status != ApprovalTaskStatus.Returned
            || returned.WorkflowStepId is null || !version.Steps.Any(x => x.Id == returned.WorkflowStepId))
            throw new DomainException("找不到可追溯的原退回關卡，請聯絡管理員確認後再重送。");

        var original = returned;
        var visited = new HashSet<Guid> { returned.Id };
        while (original.DelegatedFromTaskId is { } parentId)
        {
            if (!visited.Add(parentId) || !tasks.TryGetValue(parentId, out var parent)
                || parent.WorkflowInstanceId != workflow.Id || parent.Round != returned.Round
                || parent.WorkflowStepId != returned.WorkflowStepId || parent.Status != ApprovalTaskStatus.Delegated)
                throw new DomainException("轉簽來源不完整或不一致，請聯絡管理員確認後再重送。");
            original = parent;
        }

        var restarted = !string.Equals(workflow.LastSubmittedConditionHash, conditionHash, StringComparison.Ordinal);
        if (restarted) return new ResubmissionPlan(route, returned, true);

        var index = route.ToList().FindIndex(x => x.WorkflowStepId == returned.WorkflowStepId);
        if (index < 0 || route[index].ApproverId != workflow.ResolveAssignee(original.ScheduledProxyOriginalUserId ?? original.AssigneeId))
            throw new DomainException("原關卡或原簽核人與案件快照不一致，請聯絡管理員確認後再重送。");
        return new ResubmissionPlan(route.Skip(index).ToList(), returned, false);
    }
}
