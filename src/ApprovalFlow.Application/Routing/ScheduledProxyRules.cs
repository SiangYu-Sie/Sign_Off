using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;

namespace ApprovalFlow.Application.Routing;

public static class ScheduledProxyRules
{
    public static DateOnly TaipeiDate(DateTime utc) => DateOnly.FromDateTime(
        new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToOffset(TimeSpan.FromHours(8)).DateTime);

    public static void Validate(ScheduledApprovalProxy candidate, IReadOnlyList<ScheduledApprovalProxy> existing)
    {
        var active = existing.Where(x => x.CancelledAtUtc is null).ToList();
        if (active.Any(x => x.PrincipalId == candidate.PrincipalId && x.StartDate <= candidate.EndDate && x.EndDate >= candidate.StartDate))
            throw new DomainException("此原簽核人在所選日期已有代理設定，期間不可重疊。");
        var pending = new Stack<(Guid person, DateOnly from, DateOnly to)>();
        pending.Push((candidate.ProxyId, candidate.StartDate, candidate.EndDate));
        var visited = new HashSet<(Guid, DateOnly, DateOnly)>();
        while (pending.TryPop(out var current))
        {
            if (current.person == candidate.PrincipalId) throw new DomainException("此設定會在重疊期間形成代理循環。");
            if (!visited.Add(current)) continue;
            foreach (var edge in active.Where(x => x.PrincipalId == current.person && x.StartDate <= current.to && x.EndDate >= current.from))
                pending.Push((edge.ProxyId, edge.StartDate > current.from ? edge.StartDate : current.from,
                    edge.EndDate < current.to ? edge.EndDate : current.to));
        }
    }
}
