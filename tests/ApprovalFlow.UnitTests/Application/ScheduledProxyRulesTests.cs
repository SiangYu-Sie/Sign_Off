using ApprovalFlow.Application.Routing;
using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;

namespace ApprovalFlow.UnitTests.Application;

public sealed class ScheduledProxyRulesTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid();
    private static ScheduledApprovalProxy Edge(Guid from, Guid to, int first, int last) =>
        new(from, to, new DateOnly(2026, 11, first), new DateOnly(2026, 11, last), "期間代理", DateTime.UtcNow);
    [Theory]
    [InlineData("2026-11-01T15:59:59Z", 1)]
    [InlineData("2026-11-01T16:00:00Z", 2)]
    public void DateUsesTaipeiBoundary(string time, int day) =>
        Assert.Equal(new DateOnly(2026, 11, day), ScheduledProxyRules.TaipeiDate(DateTimeOffset.Parse(time).UtcDateTime));
    [Fact]
    public void OverlapIncludesBothBoundaryDays() =>
        Assert.Throws<DomainException>(() => ScheduledProxyRules.Validate(Edge(A, C, 10, 20), [Edge(A, B, 1, 10)]));
    [Fact]
    public void CancelledAndAdjacentPeriodsDoNotOverlap()
    {
        var cancelled = Edge(A, B, 1, 20); cancelled.Cancel("取消", DateTime.UtcNow);
        ScheduledProxyRules.Validate(Edge(A, C, 11, 20), [cancelled, Edge(A, B, 1, 10)]);
    }
    [Fact]
    public void CyclesRequireAnActualCommonDate()
    {
        var graph = new[] { Edge(A, B, 1, 10), Edge(B, C, 5, 20) };
        ScheduledProxyRules.Validate(Edge(C, A, 11, 15), graph);
        Assert.Throws<DomainException>(() => ScheduledProxyRules.Validate(Edge(C, A, 10, 15), graph));
    }
    [Fact]
    public void ReverseProxyCanStartAfterOriginalExpires() =>
        ScheduledProxyRules.Validate(Edge(B, A, 11, 20), [Edge(A, B, 1, 10)]);
    [Fact]
    public void RejectSelfAndInvalidDates()
    {
        Assert.Throws<DomainException>(() => Edge(A, A, 1, 2));
        Assert.Throws<DomainException>(() => Edge(A, B, 2, 1));
    }
}
